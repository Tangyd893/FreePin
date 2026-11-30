using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FreePin.Imaging;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace FreePin.Services
{
    public sealed class OcrService
    {
        private static readonly Regex ChineseSpace = new Regex(
            @"(?<=[\u3400-\u9fff])\s+(?=[\u3400-\u9fff])", RegexOptions.Compiled);
        private static readonly Regex MultiSpace = new Regex(@"\s+", RegexOptions.Compiled);
        private static readonly Regex SpaceBeforePunctuation = new Regex(
            @"\s+([,.!?;:)\]}，。！？；：、）】》”’])", RegexOptions.Compiled);
        private static readonly Regex SpaceAfterOpening = new Regex(
            @"([(\[{（【《“‘])\s+", RegexOptions.Compiled);
        private static readonly Regex HasAnyLetterOrDigit = new Regex(
            @"[\p{L}\p{N}]", RegexOptions.Compiled);
        private static readonly Regex TrailingCapital = new Regex(
            @"\b([a-z]{1,})([A-Z])\b", RegexOptions.Compiled);

        private readonly OcrEngine _engine;

        public OcrService()
        {
            try
            {
                Language language = OcrEngine.AvailableRecognizerLanguages
                    .FirstOrDefault(l => l.LanguageTag.StartsWith("zh", StringComparison.OrdinalIgnoreCase));
                _engine = language != null
                    ? OcrEngine.TryCreateFromLanguage(language)
                    : OcrEngine.TryCreateFromUserProfileLanguages();
            }
            catch (Exception ex)
            {
                Log.Error("初始化 Windows OCR 失败", ex);
            }
        }

        public bool IsAvailable
        {
            get { return _engine != null; }
        }

        public string LanguageName
        {
            get
            {
                if (_engine == null)
                    return "不可用";
                return _engine.RecognizerLanguage.DisplayName + " (" +
                       _engine.RecognizerLanguage.LanguageTag + ")";
            }
        }

        /// <summary>
        /// Recognises text in the image.
        ///
        /// Dark captures (movie frames, dark themed apps) get one or two white-ink
        /// binarisation passes first: the Windows engine reads subtitle style text
        /// far more reliably that way than from the raw frame, where a busy
        /// background swallows thin strokes. Light captures (documents, most UI)
        /// are recognised as-is, with an upscaled retry when the first result
        /// looks broken.
        /// </summary>
        public async Task<string> RecognizeAsync(BitmapSource source)
        {
            if (_engine == null)
                throw new InvalidOperationException("系统 OCR 不可用。请确认 Windows 已安装中文语言包。");
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            BitmapSource prepared = ImageUtil.ScaleDown(source, (int)OcrEngine.MaxImageDimension);
            BitmapSource frame = ToBgra32(prepared);
            int width = frame.PixelWidth;
            int height = frame.PixelHeight;
            if (width <= 0 || height <= 0)
                return string.Empty;

            int stride = width * 4;
            var pixels = new byte[stride * height];
            frame.CopyPixels(pixels, stride, 0);

            string text = IsDark(pixels)
                ? await RecognizeDarkAsync(pixels, width, height)
                : await RecognizeLightAsync(pixels, width, height);

            // Nothing usable came out (dark text on a dark background, or a crop
            // that is mostly background): retry on the untouched image.
            if (!HasAnyLetterOrDigit.IsMatch(text ?? string.Empty))
            {
                string raw = await RecognizePixelsAsync(pixels, width, height);
                if (HasAnyLetterOrDigit.IsMatch(raw ?? string.Empty))
                    text = raw;
            }

            return Normalize(RemoveStrayCjk(text));
        }

        private async Task<string> RecognizeDarkAsync(byte[] pixels, int width, int height)
        {
            string best = null;
            int bestScore = int.MinValue;

            // The engine is sensitive to where the threshold lands; 200 keeps the
            // glyph core, 170 keeps thin strokes. Usually the first one wins.
            foreach (byte threshold in new byte[] { 200, 170 })
            {
                byte[] binarized = Binarize(pixels, threshold);
                string candidate = await RecognizePixelsAsync(binarized, width, height);
                int score = ScoreText(candidate);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }

                if (LooksClean(candidate))
                    break;
            }

            return best ?? string.Empty;
        }

        private async Task<string> RecognizeLightAsync(byte[] pixels, int width, int height)
        {
            string best = await RecognizePixelsAsync(pixels, width, height);
            int bestScore = ScoreText(best);
            if (LooksClean(best) && bestScore >= 0)
                return best;

            // Small crops benefit from a 2x pass: the engine stops confusing
            // "fox" with "f0)(" when the glyphs are bigger. Nearest neighbour
            // keeps the glyph edges crisp, which keeps the word gaps intact.
            if ((long)width * height > 1200000)
                return best;

            int upscaledWidth = width * 2;
            int upscaledHeight = height * 2;
            byte[] upscaledPixels = UpscaleNearest(pixels, width, height, 2);

            string second = await RecognizePixelsAsync(upscaledPixels, upscaledWidth, upscaledHeight);
            return ScoreText(second) > bestScore ? second : best;
        }

        /// <summary>
        /// True when nothing in the result looks like an OCR artifact: no token
        /// mixing letters with inner punctuation and at least a few characters.
        /// </summary>
        private static bool LooksClean(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return false;

            int letters = 0;
            foreach (string line in text.Replace("\r\n", "\n").Split('\n'))
            {
                foreach (string token in line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    bool hasLetter = false;
                    for (int i = 0; i < token.Length; i++)
                    {
                        char c = token[i];
                        if (char.IsLetterOrDigit(c) || IsCjk(c))
                        {
                            hasLetter = true;
                            continue;
                        }

                        // Punctuation in the middle of a token is the tell-tale
                        // sign of a misread glyph ("f0)(Jumps"); edge punctuation
                        // ("end.", "(hello)") is normal.
                        if (i > 0 && i < token.Length - 1)
                            return false;
                    }

                    if (hasLetter)
                        letters++;
                }
            }

            return letters >= 3;
        }

        private async Task<string> RecognizePixelsAsync(byte[] bgraPixels, int width, int height)
        {
            using (SoftwareBitmap bitmap = SoftwareBitmap.CreateCopyFromBuffer(
                       bgraPixels.AsBuffer(), BitmapPixelFormat.Bgra8, width, height,
                       BitmapAlphaMode.Premultiplied))
            {
                OcrResult result = await _engine.RecognizeAsync(bitmap);
                return FormatLines(result);
            }
        }

        /// <summary>
        /// Windows OCR's OcrResult.Text joins every recognized line into one
        /// string. Rebuild each line from its words instead: the engine inserts a
        /// space between every token, which is wrong inside Chinese sentences and
        /// around punctuation.
        /// </summary>
        private static string FormatLines(OcrResult result)
        {
            if (result == null)
                return string.Empty;

            var lines = new List<string>();
            if (result.Lines != null)
            {
                foreach (OcrLine line in result.Lines)
                {
                    string normalized = NormalizeLine(BuildLine(line));
                    if (normalized.Length > 0)
                        lines.Add(normalized);
                }
            }

            if (lines.Count == 0)
                return Normalize(result.Text);
            return string.Join(Environment.NewLine, lines);
        }

        private static string BuildLine(OcrLine line)
        {
            if (line == null)
                return string.Empty;
            if (line.Words == null || line.Words.Count == 0)
                return line.Text ?? string.Empty;

            var builder = new StringBuilder();
            string previous = null;
            foreach (OcrWord word in line.Words)
            {
                string text = word.Text ?? string.Empty;
                if (text.Length == 0)
                    continue;

                if (previous != null && NeedsSpace(previous, text))
                    builder.Append(' ');
                builder.Append(text);
                previous = text;
            }

            return builder.ToString();
        }

        private static bool NeedsSpace(string previous, string next)
        {
            char before = previous[previous.Length - 1];
            char after = next[0];

            // No space only inside pure CJK runs; a CJK/latin boundary keeps one,
            // e.g. "我在用 FreePin".
            if (IsCjk(before) && IsCjk(after))
                return false;
            if (IsPunctuation(after))
                return false;
            if (IsOpeningPunctuation(before))
                return false;
            return char.IsLetterOrDigit(before) || char.IsLetterOrDigit(after);
        }

        private static bool IsCjk(char value)
        {
            return (value >= '\u3400' && value <= '\u9fff') ||
                   (value >= '\uf900' && value <= '\ufaff') ||
                   (value >= '\u3040' && value <= '\u30ff');
        }

        private static bool IsPunctuation(char value)
        {
            if (char.IsPunctuation(value) || char.IsSymbol(value))
                return true;
            return value == '\u3001' || value == '\u3002' || value == '\u300a' ||
                   value == '\u300b' || value == '\uff0c' || value == '\uff01' ||
                   value == '\uff1f' || value == '\uff1b' || value == '\uff1a';
        }

        private static bool IsOpeningPunctuation(char value)
        {
            return value == '(' || value == '[' || value == '{' || value == '\u201c' ||
                   value == '\u2018' || value == '\uff08' || value == '\u3010' ||
                   value == '\u300a' || value == '\uff1a';
        }

        private static bool IsDark(byte[] bgraPixels)
        {
            long sum = 0;
            int count = 0;
            for (int i = 0; i < bgraPixels.Length; i += 4)
            {
                sum += (bgraPixels[i] * 114 + bgraPixels[i + 1] * 587 + bgraPixels[i + 2] * 299) / 1000;
                count++;
            }

            return count > 0 && sum / count < 128;
        }

        private static byte[] Binarize(byte[] source, byte threshold)
        {
            var result = new byte[source.Length];
            for (int i = 0; i < source.Length; i += 4)
            {
                int luma = (source[i] * 114 + source[i + 1] * 587 + source[i + 2] * 299) / 1000;
                byte value = luma >= threshold ? (byte)0 : (byte)255;
                result[i] = value;
                result[i + 1] = value;
                result[i + 2] = value;
                result[i + 3] = 255;
            }

            return result;
        }

        private static byte[] UpscaleNearest(byte[] pixels, int width, int height, int factor)
        {
            int targetWidth = width * factor;
            int targetHeight = height * factor;
            var result = new byte[targetWidth * 4 * targetHeight];
            for (int y = 0; y < height; y++)
            {
                int sourceRow = y * width * 4;
                for (int x = 0; x < width; x++)
                {
                    int sourceOffset = sourceRow + x * 4;
                    for (int dy = 0; dy < factor; dy++)
                    {
                        int targetRow = (y * factor + dy) * targetWidth * 4;
                        for (int dx = 0; dx < factor; dx++)
                        {
                            int targetOffset = targetRow + (x * factor + dx) * 4;
                            result[targetOffset] = pixels[sourceOffset];
                            result[targetOffset + 1] = pixels[sourceOffset + 1];
                            result[targetOffset + 2] = pixels[sourceOffset + 2];
                            result[targetOffset + 3] = pixels[sourceOffset + 3];
                        }
                    }
                }
            }

            return result;
        }

        private static BitmapSource ToBgra32(BitmapSource source)
        {
            if (source.Format == PixelFormats.Bgra32)
                return source;
            var converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            converted.Freeze();
            return converted;
        }

        private static int ScoreText(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return int.MinValue / 2;

            int letters = 0;
            int brokenTokens = 0;
            int straySingleCjk = 0;
            foreach (string line in text.Replace("\r\n", "\n").Split('\n'))
            {
                int lineLatin = 0;
                var tokens = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string token in tokens)
                {
                    bool hasLetterOrDigit = false;
                    bool hasInnerPunctuation = false;
                    bool hasCjk = false;
                    foreach (char c in token)
                    {
                        if (IsCjk(c))
                        {
                            hasCjk = true;
                            letters++;
                        }
                        else if (char.IsLetterOrDigit(c))
                        {
                            hasLetterOrDigit = true;
                            letters++;
                            if (c < 128)
                                lineLatin++;
                        }
                        else if (token.Length > 1 && !IsPunctuation(c))
                        {
                            hasInnerPunctuation = true;
                        }
                    }

                    if (hasLetterOrDigit && hasInnerPunctuation)
                        brokenTokens++;
                    if (hasCjk && token.Length == 1 && lineLatin >= 8)
                        straySingleCjk++;
                }
            }

            return letters - brokenTokens * 4 - straySingleCjk * 3;
        }

        /// <summary>
        /// Drops a lone CJK character sitting inside an otherwise Latin line
        /// ("wanted 削 that"): that is the engine misreading a bright blob, not
        /// text the user wants.
        /// </summary>
        private static string RemoveStrayCjk(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return text;

            var lines = new List<string>();
            foreach (string rawLine in text.Replace("\r\n", "\n").Split('\n'))
            {
                string line = rawLine;
                int latin = line.Count(c => c < 128 && char.IsLetterOrDigit(c));
                int cjk = line.Count(IsCjk);
                if (latin >= 12 && cjk == 1)
                {
                    var tokens = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                    if (tokens.RemoveAll(t => t.Length == 1 && IsCjk(t[0])) > 0)
                        line = string.Join(" ", tokens);
                }

                lines.Add(line);
            }

            return string.Join(Environment.NewLine, lines);
        }

        private static string NormalizeLine(string line)
        {
            if (string.IsNullOrWhiteSpace(line))
                return string.Empty;

            string value = MultiSpace.Replace(line, " ").Trim();
            value = SpaceBeforePunctuation.Replace(value, "$1");
            value = SpaceAfterOpening.Replace(value, "$1");
            value = ChineseSpace.Replace(value, string.Empty);
            // "whO" -> "who": a capital letter at the end of an otherwise lower
            // case word is almost always an OCR artifact.
            value = TrailingCapital.Replace(value, m => m.Groups[1].Value +
                                                       char.ToLowerInvariant(m.Groups[2].Value[0]));
            return value.Trim();
        }

        private static string Normalize(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return string.Empty;

            var lines = new List<string>();
            foreach (string rawLine in text.Replace("\r\n", "\n").Split('\n'))
            {
                string line = NormalizeLine(rawLine);
                if (line.Length > 0)
                    lines.Add(line);
            }
            return string.Join(Environment.NewLine, lines);
        }
    }
}
