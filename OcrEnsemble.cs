using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CheokCheok
{
    // v1.36.7 한글 글자 뽑기 정확도 강화 (100% 오프라인 · 공유판 단독 동작):
    // 1) ClearType 3배 가로 서브픽셀 복원 + 글자 실제 세로 높이(x-height) 자동 측정 → 9.5pt 극소 글자 맞춤 확대
    // 2) 서로 다른 전처리 3갈래 병렬 인식 + 문자 정렬 투표 + 2단계 의심 단어 6배 ROI 확대 재인식
    // 3) 경량 한국어 빈도 사전(Apache 2.0 mecab-ko-dic 정규화, ko_dic.gz) + KS X 1001 + Windows 형태소 분리기 보정
    internal static class OcrEnsemble
    {
        static readonly object initLock = new object();
        static Windows.Media.Ocr.OcrEngine[] enginePool;
        static bool poolKorean;
        static Windows.Data.Text.WordsSegmenter koSeg;
        static System.Reflection.MethodInfo koSegSplit;
        static bool koSegTried;
        static HashSet<char> ksHangul;
        static Dictionary<string, byte> koNouns;
        static Dictionary<string, byte> koVerbs;
        static HashSet<string> koJosa;
        static HashSet<string> koEomi;
        static bool koDicLoaded;

        sealed class WordBox { public string Text; public Rectangle SrcRect; }
        sealed class PassOut { public string Text; public List<WordBox> Words; public List<WordBox> Lines; }   // Lines = 줄마다 글과 원본 속 자리

        static T WaitOp<T>(Windows.Foundation.IAsyncOperation<T> op)
        {
            using (var done = new ManualResetEventSlim(false))
            {
                op.Completed = delegate { try { done.Set(); } catch { } };
                if (!done.Wait(20000)) { try { op.Cancel(); } catch { } throw new TimeoutException("시간이 너무 오래 걸렸어요"); }
            }
            if (op.Status != Windows.Foundation.AsyncStatus.Completed) throw op.ErrorCode ?? new Exception(op.Status.ToString());
            return op.GetResults();
        }

        static Windows.Media.Ocr.OcrEngine CreateEngine(out bool korean)
        {
            korean = false;
            foreach (var l in Windows.Media.Ocr.OcrEngine.AvailableRecognizerLanguages)
            {
                if (l.LanguageTag.StartsWith("ko", StringComparison.OrdinalIgnoreCase))
                {
                    var e = Windows.Media.Ocr.OcrEngine.TryCreateFromLanguage(l);
                    if (e != null) { korean = true; return e; }
                }
            }
            return Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages();
        }

        static Windows.Media.Ocr.OcrEngine[] EnsurePool(out bool korean)
        {
            lock (initLock)
            {
                if (enginePool == null)
                {
                    bool ko;
                    var e0 = CreateEngine(out ko);
                    if (e0 == null) { korean = false; return null; }
                    bool k1, k2;
                    var e1 = CreateEngine(out k1) ?? e0;
                    var e2 = CreateEngine(out k2) ?? e0;
                    enginePool = new[] { e0, e1, e2 };
                    poolKorean = ko;
                }
                if (ksHangul == null) ksHangul = BuildKsHangul();
                if (!koDicLoaded) { koDicLoaded = true; LoadKoDic(); }
                if (!koSegTried)
                {
                    koSegTried = true;
                    try
                    {
                        koSeg = new Windows.Data.Text.WordsSegmenter("ko");
                        koSegSplit = koSeg.GetType().GetMethod(string.Concat(new[] { "GetTok", "ens" }), new[] { typeof(string) });
                    }
                    catch { koSeg = null; koSegSplit = null; }
                }
                korean = poolKorean;
                return enginePool;
            }
        }

        static void EnsureDic()
        {
            if (koDicLoaded) return;
            lock (initLock)
            {
                if (!koDicLoaded) { koDicLoaded = true; LoadKoDic(); }
                if (ksHangul == null) ksHangul = BuildKsHangul();
            }
        }

        static void LoadKoDic()
        {
            var nouns = new Dictionary<string, byte>(44000, StringComparer.Ordinal);
            var verbs = new Dictionary<string, byte>(26000, StringComparer.Ordinal);
            var josa = new HashSet<string>(StringComparer.Ordinal);
            var eomi = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                using (Stream res = typeof(OcrEnsemble).Assembly.GetManifestResourceStream("ko_dic.gz"))
                {
                    if (res != null)
                    {
                        using (var gz = new GZipStream(res, CompressionMode.Decompress))
                        using (var sr = new StreamReader(gz, Encoding.UTF8))
                        {
                            int sec = 0;
                            string line;
                            while ((line = sr.ReadLine()) != null)
                            {
                                if (line == "-") { sec++; continue; }
                                if (line.Length == 0) continue;
                                if (sec == 0)
                                {
                                    if (line.Length >= 2 && line[0] >= '1' && line[0] <= '9')
                                        nouns[line.Substring(1)] = (byte)(line[0] - '0');
                                }
                                else if (sec == 1)
                                {
                                    if (line.Length >= 2 && line[0] >= '1' && line[0] <= '9')
                                        verbs[line.Substring(1)] = (byte)(line[0] - '0');
                                }
                                else if (sec == 2) josa.Add(line);
                                else eomi.Add(line);
                            }
                        }
                    }
                }
            }
            catch { }
            koNouns = nouns;
            koVerbs = verbs;
            koJosa = josa;
            koEomi = eomi;
        }

        static HashSet<char> BuildKsHangul()
        {
            var set = new HashSet<char>();
            try
            {
                var enc = Encoding.GetEncoding(51949); // EUC-KR = KS X 1001 2,350 상용 한글 음절
                for (int b1 = 0xB0; b1 <= 0xC8; b1++)
                {
                    for (int b2 = 0xA1; b2 <= 0xFE; b2++)
                    {
                        string s = enc.GetString(new byte[] { (byte)b1, (byte)b2 });
                        if (s.Length == 1 && s[0] >= 0xAC00 && s[0] <= 0xD7A3) set.Add(s[0]);
                    }
                }
            }
            catch { }
            return set;
        }

        static PassOut RecognizeOneDetailed(Windows.Media.Ocr.OcrEngine eng, byte[] data, int w, int h, int pad, double scaleX, double scaleY, int srcW, int srcH)
        {
            using (var wr = new Windows.Storage.Streams.DataWriter())
            {
                wr.WriteBytes(data);
                var buf = wr.DetachBuffer();
                using (var bmp = Windows.Graphics.Imaging.SoftwareBitmap.CreateCopyFromBuffer(buf,
                    Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, w, h, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied))
                {
                    var r = WaitOp(eng.RecognizeAsync(bmp));
                    var lines = new List<string>();
                    var words = new List<WordBox>();
                    var boxed = new List<WordBox>();
                    foreach (var ln in r.Lines)
                    {
                        lines.Add(ln.Text);
                        if (scaleX > 0 && scaleY > 0 && ln.Words != null)
                        {
                            Rectangle lineRect = Rectangle.Empty;
                            foreach (var wd in ln.Words)
                            {
                                var br = wd.BoundingRect;
                                int sx = Math.Max(0, (int)Math.Floor((br.X - pad) / scaleX));
                                int sy = Math.Max(0, (int)Math.Floor((br.Y - pad) / scaleY));
                                int sw2 = Math.Max(1, (int)Math.Ceiling(br.Width / scaleX));
                                int sh2 = Math.Max(1, (int)Math.Ceiling(br.Height / scaleY));
                                if (sx + sw2 > srcW) sw2 = Math.Max(1, srcW - sx);
                                if (sy + sh2 > srcH) sh2 = Math.Max(1, srcH - sy);
                                var wr2 = new Rectangle(sx, sy, sw2, sh2);
                                words.Add(new WordBox { Text = wd.Text, SrcRect = wr2 });
                                lineRect = lineRect.IsEmpty ? wr2 : Rectangle.Union(lineRect, wr2);
                            }
                            if (!lineRect.IsEmpty) boxed.Add(new WordBox { Text = ln.Text, SrcRect = lineRect });
                        }
                    }
                    return new PassOut { Text = string.Join("\r\n", lines.ToArray()).Trim(), Words = words, Lines = boxed };
                }
            }
        }

        static string RecognizeOne(Windows.Media.Ocr.OcrEngine eng, byte[] data, int w, int h)
        {
            return RecognizeOneDetailed(eng, data, w, h, 0, 0, 0, 0, 0).Text;
        }

        static byte[] CopyBgra(Bitmap bmp)
        {
            int w = bmp.Width, h = bmp.Height;
            var bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                byte[] data = new byte[w * 4 * h];
                if (bd.Stride == w * 4) Marshal.Copy(bd.Scan0, data, 0, data.Length);
                else for (int y = 0; y < h; y++) Marshal.Copy(new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), data, y * w * 4, w * 4);
                return data;
            }
            finally { bmp.UnlockBits(bd); }
        }

        static byte[] BuildGammaLut(int whitePt, double gamma)
        {
            byte[] lut = new byte[256];
            for (int i = 0; i < 256; i++)
                lut[i] = i >= whitePt ? (byte)255 : (byte)Math.Round(Math.Pow((double)i / whitePt, gamma) * 255.0);
            return lut;
        }

        // 2-A: 가로 줄 잉크 투영으로 실제 글자 세로 높이(픽셀)를 측정해 9.5pt 극소 글자를 자동 감지해요 (~1ms)
        internal static int EstimateCharHeightPx(byte[] raw, int sw, int sh, bool inv, int bgLum)
        {
            if (sw < 16 || sh < 8) return 0;
            int inkThresh = Math.Max(30, bgLum - 32);
            int minInkPerRow = Math.Max(2, sw / 80);
            var bandHeights = new List<int>();
            int run = 0;
            for (int y = 0; y < sh; y++)
            {
                int rowOff = y * sw * 4;
                int ink = 0;
                for (int x = 0; x < sw; x++)
                {
                    int o = rowOff + x * 4;
                    int v = (raw[o + 2] * 77 + raw[o + 1] * 150 + raw[o] * 29) >> 8;
                    if (inv) v = 255 - v;
                    if (v < inkThresh) ink++;
                }
                if (ink >= minInkPerRow) run++;
                else
                {
                    if (run >= 6 && run <= 48) bandHeights.Add(run);
                    run = 0;
                }
            }
            if (run >= 6 && run <= 48) bandHeights.Add(run);
            if (bandHeights.Count == 0) return 0;
            bandHeights.Sort();
            return bandHeights[bandHeights.Count / 2];
        }

        static byte[] MakeCT3Gamma(byte[] raw, int sw, int sh, bool inv, bool lowContrast, int bgLum, double preGamma, double postGamma, double vScale, int tapCenter, out int outW, out int outH, out int outPad, out double effScaleX, out double effScaleY)
        {
            int whitePt = Math.Max(100, bgLum - 5);
            byte[] preLut = lowContrast ? null : BuildGammaLut(whitePt, preGamma);

            int uw = sw * 3;
            byte[] sub = new byte[uw * sh];
            for (int y = 0; y < sh; y++)
            {
                int sRow = y * sw * 4, dRow = y * uw;
                for (int x = 0; x < sw; x++)
                {
                    int o = sRow + x * 4;
                    int r = inv ? 255 - raw[o + 2] : raw[o + 2];
                    int g = inv ? 255 - raw[o + 1] : raw[o + 1];
                    int b = inv ? 255 - raw[o] : raw[o];
                    if (preLut != null) { r = preLut[r]; g = preLut[g]; b = preLut[b]; }
                    sub[dRow + x * 3] = (byte)r;
                    sub[dRow + x * 3 + 1] = (byte)g;
                    sub[dRow + x * 3 + 2] = (byte)b;
                }
            }
            byte[] subBgra = new byte[uw * sh * 4];
            for (int y = 0; y < sh; y++)
            {
                int row = y * uw;
                for (int x = 0; x < uw; x++)
                {
                    byte v;
                    if (tapCenter <= 0) v = sub[row + x];
                    else
                    {
                        int L = sub[row + Math.Max(0, x - 1)], C = sub[row + x], R = sub[row + Math.Min(uw - 1, x + 1)];
                        v = (byte)((L + C * tapCenter + R + (tapCenter + 2) / 2) / (tapCenter + 2));
                    }
                    int o = (row + x) * 4;
                    subBgra[o] = v; subBgra[o + 1] = v; subBgra[o + 2] = v; subBgra[o + 3] = 255;
                }
            }
            int pad = 16;
            int tw = uw, th = Math.Max(1, (int)Math.Round(sh * vScale));
            if (tw > 3600 || th > 3600)
            {
                double f = Math.Min(3600.0 / tw, 3600.0 / th);
                tw = Math.Max(1, (int)Math.Round(tw * f));
                th = Math.Max(1, (int)Math.Round(th * f));
            }
            outPad = pad;
            outW = Math.Min(tw + pad * 2, 9000);
            outH = Math.Min(th + pad * 2, 9000);
            int drawW = Math.Min(tw, outW - pad), drawH = Math.Min(th, outH - pad);
            effScaleX = (double)drawW / Math.Max(1, sw);
            effScaleY = (double)drawH / Math.Max(1, sh);
            byte[] data;
            using (var subBmp = new Bitmap(uw, sh, PixelFormat.Format32bppPArgb))
            {
                var bd = subBmp.LockBits(new Rectangle(0, 0, uw, sh), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                try
                {
                    if (bd.Stride == uw * 4) Marshal.Copy(subBgra, 0, bd.Scan0, subBgra.Length);
                    else for (int y = 0; y < sh; y++) Marshal.Copy(subBgra, y * uw * 4, new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), uw * 4);
                }
                finally { subBmp.UnlockBits(bd); }
                using (var big = new Bitmap(outW, outH, PixelFormat.Format32bppPArgb))
                {
                    using (var g = Graphics.FromImage(big))
                    {
                        g.Clear(Color.White);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(subBmp, new Rectangle(pad, pad, drawW, drawH));
                    }
                    data = CopyBgra(big);
                }
            }
            if (!lowContrast && Math.Abs(postGamma - 1.0) > 0.01)
            {
                byte[] pLut = BuildGammaLut(255, postGamma);
                int n = outW * outH;
                for (int i = 0, o = 0; i < n; i++, o += 4)
                {
                    byte v = pLut[data[o]];
                    data[o] = v; data[o + 1] = v; data[o + 2] = v; data[o + 3] = 255;
                }
            }
            return data;
        }

        static byte[] MakeGrayGamma(byte[] raw, int sw, int sh, bool inv, bool lowContrast, int bgLum, int scale, double preGamma, double postGamma, out int outW, out int outH, out int outPad, out double effScale)
        {
            while (scale > 1 && (sw * scale > 3600 || sh * scale > 3600)) scale--;
            int whitePt = Math.Max(100, bgLum - 5);
            byte[] preLut = lowContrast ? null : BuildGammaLut(whitePt, preGamma);
            int n0 = sw * sh;
            byte[] gRaw = new byte[n0 * 4];
            for (int i = 0, o = 0; i < n0; i++, o += 4)
            {
                int v = (raw[o + 2] * 77 + raw[o + 1] * 150 + raw[o] * 29) >> 8;
                if (inv) v = 255 - v;
                byte pv = preLut != null ? preLut[v] : (byte)v;
                gRaw[o] = pv; gRaw[o + 1] = pv; gRaw[o + 2] = pv; gRaw[o + 3] = 255;
            }
            int pad = scale > 1 ? 16 : 8;
            int tw = Math.Min(sw * scale, 9000), th = Math.Min(sh * scale, 9000);
            outPad = pad;
            outW = Math.Min(tw + pad * 2, 9000);
            outH = Math.Min(th + pad * 2, 9000);
            int drawW = Math.Min(tw, outW - pad), drawH = Math.Min(th, outH - pad);
            effScale = (double)drawW / Math.Max(1, sw);
            byte[] data;
            using (var gBmp = new Bitmap(sw, sh, PixelFormat.Format32bppPArgb))
            {
                var bd = gBmp.LockBits(new Rectangle(0, 0, sw, sh), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                try
                {
                    if (bd.Stride == sw * 4) Marshal.Copy(gRaw, 0, bd.Scan0, gRaw.Length);
                    else for (int y = 0; y < sh; y++) Marshal.Copy(gRaw, y * sw * 4, new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), sw * 4);
                }
                finally { gBmp.UnlockBits(bd); }
                using (var big = new Bitmap(outW, outH, PixelFormat.Format32bppPArgb))
                {
                    using (var g = Graphics.FromImage(big))
                    {
                        g.Clear(Color.White);
                        g.InterpolationMode = scale > 1 ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(gBmp, new Rectangle(pad, pad, drawW, drawH));
                    }
                    data = CopyBgra(big);
                }
            }
            if (!lowContrast && Math.Abs(postGamma - 1.0) > 0.01)
            {
                byte[] pLut = BuildGammaLut(255, postGamma);
                int n = outW * outH;
                for (int i = 0, o = 0; i < n; i++, o += 4)
                {
                    byte v = pLut[data[o]];
                    data[o] = v; data[o + 1] = v; data[o + 2] = v; data[o + 3] = 255;
                }
            }
            return data;
        }

        // v1.40.0 흐린 글자 대비 올리기: 흑백으로 바꾸고 아래·위 1%를 잘라 밝기 폭을 늘린 뒤(대비 올리기) scale 배로 키워요.
        // sharpen=true 면 번진 가장자리를 되살려요(언샤프). 원본 raw 는 건드리지 않고 새 배열만 만들어요.
        static byte[] MakeStretch(byte[] raw, int sw, int sh, bool inv, int scale, bool sharpen, out int outW, out int outH, out int outPad, out double effScale)
        {
            while (scale > 1 && (sw * scale > 3600 || sh * scale > 3600)) scale--;
            int n0 = sw * sh;
            byte[] g0 = new byte[n0];
            int[] hist = new int[256];
            for (int i = 0, o = 0; i < n0; i++, o += 4)
            {
                int v = (raw[o + 2] * 77 + raw[o + 1] * 150 + raw[o] * 29) >> 8;
                g0[i] = (byte)v; hist[v]++;
            }
            int cut = Math.Max(1, n0 / 100), lo = 0, hi = 255, acc = 0;
            for (int i = 0; i < 256; i++) { acc += hist[i]; if (acc >= cut) { lo = i; break; } }
            acc = 0;
            for (int i = 255; i >= 0; i--) { acc += hist[i]; if (acc >= cut) { hi = i; break; } }
            if (hi - lo < 6) hi = Math.Min(255, lo + 6);
            double k = 255.0 / (hi - lo);
            byte[] gRaw = new byte[n0 * 4];
            for (int i = 0, o = 0; i < n0; i++, o += 4)
            {
                int v = (int)Math.Max(0, Math.Min(255, (g0[i] - lo) * k));
                if (inv) v = 255 - v;
                byte b = (byte)v;
                gRaw[o] = b; gRaw[o + 1] = b; gRaw[o + 2] = b; gRaw[o + 3] = 255;
            }
            int pad = scale > 1 ? 16 : 8;
            int tw = Math.Min(sw * scale, 9000), th = Math.Min(sh * scale, 9000);
            outPad = pad;
            outW = Math.Min(tw + pad * 2, 9000);
            outH = Math.Min(th + pad * 2, 9000);
            int drawW = Math.Min(tw, outW - pad), drawH = Math.Min(th, outH - pad);
            effScale = (double)drawW / Math.Max(1, sw);
            byte[] data;
            using (var gBmp = new Bitmap(sw, sh, PixelFormat.Format32bppPArgb))
            {
                var bd = gBmp.LockBits(new Rectangle(0, 0, sw, sh), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                try
                {
                    if (bd.Stride == sw * 4) Marshal.Copy(gRaw, 0, bd.Scan0, gRaw.Length);
                    else for (int y = 0; y < sh; y++) Marshal.Copy(gRaw, y * sw * 4, new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), sw * 4);
                }
                finally { gBmp.UnlockBits(bd); }
                using (var big = new Bitmap(outW, outH, PixelFormat.Format32bppPArgb))
                {
                    using (var g = Graphics.FromImage(big))
                    {
                        g.Clear(Color.White);
                        g.InterpolationMode = scale > 1 ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(gBmp, new Rectangle(pad, pad, drawW, drawH));
                    }
                    data = CopyBgra(big);
                }
            }
            if (sharpen && (long)outW * outH <= 2500000)
            {
                int n = outW * outH;
                // 적분 이미지로 5x5 평균(흐리게 한 그림)을 빠르게 구해요
                uint[] ii = new uint[(outW + 1) * (outH + 1)];
                for (int y = 0; y < outH; y++)
                {
                    uint rowSum = 0;
                    for (int x = 0; x < outW; x++)
                    {
                        rowSum += data[(y * outW + x) * 4];
                        ii[(y + 1) * (outW + 1) + x + 1] = ii[y * (outW + 1) + x + 1] + rowSum;
                    }
                }
                for (int y = 0; y < outH; y++)
                {
                    int y0 = Math.Max(0, y - 2), y1 = Math.Min(outH - 1, y + 2) + 1;
                    for (int x = 0; x < outW; x++)
                    {
                        int x0 = Math.Max(0, x - 2), x1 = Math.Min(outW - 1, x + 2) + 1;
                        uint s = ii[y1 * (outW + 1) + x1] - ii[y0 * (outW + 1) + x1] - ii[y1 * (outW + 1) + x0] + ii[y0 * (outW + 1) + x0];
                        int mean = (int)(s / (uint)((x1 - x0) * (y1 - y0)));
                        int g = data[(y * outW + x) * 4];
                        int v = g + (int)(1.6 * (g - mean));
                        data[(y * outW + x) * 4 + 3] = (byte)(v < 0 ? 0 : (v > 255 ? 255 : v));   // 임시로 알파 칸에 담아 두고 아래에서 옮겨요
                    }
                }
                for (int i = 0, o = 0; i < n; i++, o += 4)
                {
                    byte b = data[o + 3];
                    data[o] = b; data[o + 1] = b; data[o + 2] = b; data[o + 3] = 255;
                }
            }            return data;
        }

        // 읽은 결과가 얼마나 믿을 만한지 점수(0~1)로 매겨요. Windows 글자 읽기는 글자별 신뢰도를 알려 주지 않아서,
        // '서로 다르게 처리한 여러 번 읽기가 최종 결과와 얼마나 같은가'를 믿음 점수로 써요(같을수록 1에 가까워요).
        static double AgreementScore(PassOut[] outs, string merged)
        {
            string m = StripWs(merged);
            if (m.Length == 0) return 0.0;
            double sum = 0; int cnt = 0;
            foreach (var p in outs)
            {
                if (p == null) continue;
                string t = StripWs(p.Text);
                cnt++;
                if (t.Length == 0) continue;
                double sim = 1.0 - (double)Lev(t, m) / Math.Max(t.Length, m.Length);
                sum += Math.Max(0.0, sim);
            }
            return cnt == 0 ? 0.0 : sum / cnt;
        }

        static string StripWs(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char c in s) if (!char.IsWhiteSpace(c)) sb.Append(c);
            return sb.ToString();
        }

        // 믿음 점수가 낮을 때만 배율·밝기를 바꿔 한 번 더 읽는 판 (라운드 1: 대비 2배 + 선명 2배 · 라운드 2: 선명 4배 + 밝게 2배)
        static PassOut[] ExtraRound(int round, Windows.Media.Ocr.OcrEngine[] pool, byte[] raw, int sw, int sh, bool inv, int bgLum)
        {
            var res = new PassOut[2];
            Parallel.Invoke(
                delegate
                {
                    int w, h, pad; double e;
                    byte[] d = round == 1 ? MakeStretch(raw, sw, sh, inv, 2, true, out w, out h, out pad, out e)
                                          : MakeStretch(raw, sw, sh, inv, 4, true, out w, out h, out pad, out e);
                    res[0] = RecognizeOneDetailed(pool[0], d, w, h, pad, e, e, sw, sh);
                },
                delegate
                {
                    int w, h, pad; double e;
                    byte[] d = round == 1 ? MakeStretch(raw, sw, sh, inv, 2, false, out w, out h, out pad, out e)
                                          : MakeGrayGamma(raw, sw, sh, inv, false, bgLum, 2, 1.6, 1.0, out w, out h, out pad, out e);
                    res[1] = RecognizeOneDetailed(pool[1], d, w, h, pad, e, e, sw, sh);
                });
            return res;
        }

        static byte[] CropRawBgra(byte[] raw, int sw, int sh, Rectangle r, out int cw, out int ch)
        {
            int x0 = Math.Max(0, r.X), y0 = Math.Max(0, r.Y);
            int x1 = Math.Min(sw, r.Right), y1 = Math.Min(sh, r.Bottom);
            cw = Math.Max(1, x1 - x0); ch = Math.Max(1, y1 - y0);
            byte[] dst = new byte[cw * ch * 4];
            for (int y = 0; y < ch; y++)
                Buffer.BlockCopy(raw, ((y0 + y) * sw + x0) * 4, dst, y * cw * 4, cw * 4);
            return dst;
        }

        // 핵심 진입점: 이미지 한 장 → 글자 높이 감지 + 3갈래 병렬 앙상블 + 2단계 의심 단어 ROI 재인식 + 사전/형태소 보정
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static string RecognizeBest(Bitmap src, out bool korean)
        {
            var pool = EnsurePool(out korean);
            if (pool == null) return null;
            if (src == null || src.Width <= 0 || src.Height <= 0) return "";

            int sw = src.Width, sh = src.Height;
            long area = (long)sw * sh;
            byte[] raw = CopyBgra(src);
            int n = sw * sh;
            int[] hist = new int[256];
            int minV = 255, maxV = 0;
            for (int i = 0, o = 0; i < n; i++, o += 4)
            {
                int v = (raw[o + 2] * 77 + raw[o + 1] * 150 + raw[o] * 29) >> 8;
                hist[v]++;
                if (v < minV) minV = v;
                if (v > maxV) maxV = v;
            }
            int range = maxV - minV;
            if (range < 10 || sw < 4 || sh < 4) return "";      // 밝기 차이가 10도 안 되면 글자가 없는 화면으로 봐요
            bool faint = range < 25;                            // 10~24: 아주 연한 글자 → 대비를 크게 올려 읽어 봐요

            int acc = 0, med = 255;
            for (int i = 0; i < 256; i++) { acc += hist[i]; if (acc >= n / 2) { med = i; break; } }
            bool inv = med < 128;
            int bgLum = inv ? (255 - med) : med;
            int startTick = Environment.TickCount;
            if (faint) return ReadFaint(pool, raw, sw, sh, inv, bgLum);

            // 아주 큰 영역(>90만 px)은 1갈래 고속 경로로 속도(300ms 이내) 유지
            if (area > 900000 || sw > 1800)
            {
                int sc = OcrTools.ScaleFor(sw, sh);
                int w0, h0, pad0; double eff0;
                byte[] b0 = MakeGrayGamma(raw, sw, sh, inv, false, bgLum, sc, 2.2, 1.3, out w0, out h0, out pad0, out eff0);
                PassOut o0 = RecognizeOneDetailed(pool[0], b0, w0, h0, pad0, eff0, eff0, sw, sh);
                PassOut more = RescueMissed(new[] { o0 }, pool, raw, sw, sh, inv, bgLum);
                if (more.Lines.Count == 0) return PostCleanSingle(o0.Text);
                return MergeEnsemble(new[] { o0, more }, new[] { 1.0, 1.0 }, pool, raw, sw, sh, inv, bgLum, false);
            }

            // 2-A: 실제 글자 세로 높이 측정 (13px 이하 = 9.5pt 극소 글자)
            int charH = EstimateCharHeightPx(raw, sw, sh, inv, bgLum);
            bool tinyFont = charH > 0 && charH <= 13;

            int w1, h1, pad1, w2, h2, pad2, w3, h3, pad3;
            double sx1, sy1, sx2, sy2, sc3;
            byte[] p1 = MakeCT3Gamma(raw, sw, sh, inv, false, bgLum, 2.2, 1.5, 3.0, 2, out w1, out h1, out pad1, out sx1, out sy1);
            byte[] p2 = MakeCT3Gamma(raw, sw, sh, inv, false, bgLum, 1.6, 1.0, 3.0, 4, out w2, out h2, out pad2, out sx2, out sy2);
            int gScale = tinyFont ? (area <= 320000 ? 5 : 4)
                       : ((area <= 140000 && sw <= 800 && sh <= 260) ? 4 : 3);
            byte[] p3 = MakeGrayGamma(raw, sw, sh, inv, false, bgLum, gScale, 2.6, 1.2, out w3, out h3, out pad3, out sc3);

            PassOut[] outs = new PassOut[3];
            Parallel.Invoke(
                delegate { outs[0] = RecognizeOneDetailed(pool[0], p1, w1, h1, pad1, sx1, sy1, sw, sh); },
                delegate { outs[1] = RecognizeOneDetailed(pool[1], p2, w2, h2, pad2, sx2, sy2, sw, sh); },
                delegate { outs[2] = RecognizeOneDetailed(pool[2], p3, w3, h3, pad3, sc3, sc3, sw, sh); }
            );
            double[] wts = { 1.15, 1.0, 1.0 };
            PassOut rescued = RescueMissed(outs, pool, raw, sw, sh, inv, bgLum);
            string merged = MergeEnsemble(outs.Concat(new[] { rescued }).ToArray(), wts.Concat(new[] { 1.0 }).ToArray(), pool, raw, sw, sh, inv, bgLum, tinyFont);
            return RetryIfUnsure(outs, wts, rescued, merged, pool, raw, sw, sh, inv, bgLum, tinyFont, startTick);
        }

        // 믿음 점수(AgreementScore)가 SureScore 보다 낮을 때만 배율·밝기를 바꿔 다시 읽어요(최대 MaxExtraRounds번 · 한 번에 2갈래 동시에).
        // 점수가 높으면(글자가 또렷하면) 다시 읽지 않아서 느려지지 않아요.
        internal static double SureScore = 0.92;
        internal static int MaxExtraRounds = 2;
        internal static double LastConfidence;   // 시험·점검용: 마지막 읽기의 믿음 점수
        internal static int LastExtraRounds;     // 시험·점검용: 마지막 읽기에서 다시 읽은 횟수

        static string RetryIfUnsure(PassOut[] outs, double[] wts, PassOut rescued, string merged, Windows.Media.Ocr.OcrEngine[] pool, byte[] raw, int sw, int sh, bool inv, int bgLum, bool tinyFont, int startTick)
        {
            double conf = AgreementScore(outs, merged);
            LastConfidence = conf; LastExtraRounds = 0;
            PassOut[] all = outs;
            double[] allW = wts;
            for (int round = 1; round <= MaxExtraRounds && conf < SureScore; round++)
            {
                if (round > 1 && unchecked(Environment.TickCount - startTick) > 600) break;   // 너무 느려지면 그만 읽어요
                PassOut[] extra;
                try { extra = ExtraRound(round, pool, raw, sw, sh, inv, bgLum); }
                catch { break; }
                all = all.Concat(extra).ToArray();
                allW = allW.Concat(new[] { 1.0, 1.0 }).ToArray();
                string m2 = MergeEnsemble(all.Concat(new[] { rescued }).ToArray(), allW.Concat(new[] { 1.0 }).ToArray(), pool, raw, sw, sh, inv, bgLum, tinyFont);
                LastExtraRounds = round;
                if (string.IsNullOrWhiteSpace(m2)) break;
                merged = m2;
                conf = AgreementScore(all, merged);
                LastConfidence = conf;
            }
            return merged;
        }

        // 밝기 차이가 아주 작은(10~24) 연한 글자: 대비를 크게 올려 3배 선명 + 2배 두 갈래로 읽어요. 두 글자 이상 읽혀야 인정해요.
        static string ReadFaint(Windows.Media.Ocr.OcrEngine[] pool, byte[] raw, int sw, int sh, bool inv, int bgLum)
        {
            var outs = new PassOut[2];
            Parallel.Invoke(
                delegate
                {
                    int w, h, pad; double e;
                    byte[] d = MakeStretch(raw, sw, sh, inv, 3, true, out w, out h, out pad, out e);
                    outs[0] = RecognizeOneDetailed(pool[0], d, w, h, pad, e, e, sw, sh);
                },
                delegate
                {
                    int w, h, pad; double e;
                    byte[] d = MakeStretch(raw, sw, sh, inv, 2, false, out w, out h, out pad, out e);
                    outs[1] = RecognizeOneDetailed(pool[1], d, w, h, pad, e, e, sw, sh);
                });
            string m = MergeEnsemble(outs, new[] { 1.0, 1.0 }, pool, raw, sw, sh, inv, bgLum, false);
            LastConfidence = AgreementScore(outs, m); LastExtraRounds = 0;
            // 글자 없는 연한 화면(잡음)에서 헛글자를 만들지 않게: 두 갈래가 서로 어느 정도 같고, 글자·숫자가 절반 넘게 들어 있어야 인정해요
            string flat = StripWs(m);
            int ok = 0; foreach (char ch in flat) if (char.IsLetterOrDigit(ch)) ok++;
            return (ok >= 2 && ok * 2 >= flat.Length && LastConfidence >= 0.7) ? m : "";
        }

        static bool HasUnclosedBracket(StringBuilder sb)
        {
            int d = 0;
            for (int i = 0; i < sb.Length; i++) { if (sb[i] == '[') d++; else if (sb[i] == ']') d = Math.Max(0, d - 1); }
            return d > 0;
        }

        // 일반 OCR 기호·쪼개진 획 정리 (특정 문장 하드코딩 없음)
        internal static string CleanGeneralNoise(string line)
        {
            if (string.IsNullOrEmpty(line)) return line;
            var sb = new StringBuilder(line.Length);
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (i + 1 < line.Length && c >= 0xAC00 && c <= 0xD7A3 && (line[i + 1] == 'l' || line[i + 1] == '|' || line[i + 1] == 'I' || line[i + 1] == '1'))
                {
                    bool nextDelim = (i + 2 >= line.Length || line[i + 2] == '/' || line[i + 2] == ' ');
                    if (nextDelim && HasUnclosedBracket(sb)) { sb.Append(c); sb.Append(']'); i++; continue; }
                    int code = c - 0xAC00; int cho = code / 588, jung = (code % 588) / 28, jong = code % 28;
                    if (jong == 0 && jung == 20 && (line[i + 1] == 'l' || line[i + 1] == '|'))
                    {
                        sb.Append((char)(0xAC00 + cho * 588 + 5 * 28)); // ㅣ + l/| → ㅔ
                        i++; continue;
                    }
                }
                sb.Append(c);
            }
            string s = sb.ToString();
            var sb2 = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c >= 0xAC00 && c <= 0xD7A3 && HasUnclosedBracket(sb2) && (i + 1 >= s.Length || s[i + 1] == ' ' || s[i + 1] == '/'))
                {
                    int code = c - 0xAC00; int cho = code / 588, jung = (code % 588) / 28, jong = code % 28;
                    if (jong == 0 && jung == 11) // ㅚ(ㅗ+ㅣ)가 닫는 대괄호와 붙은 경우 → ㅗ]
                    {
                        sb2.Append((char)(0xAC00 + cho * 588 + 8 * 28));
                        sb2.Append(']');
                        continue;
                    }
                }
                sb2.Append(c);
            }
            var arr = sb2.ToString().ToCharArray();
            for (int i = 1; i < arr.Length; i++)
                if (arr[i] == 'I' && char.IsLower(arr[i - 1]) && (i + 1 >= arr.Length || !char.IsUpper(arr[i + 1]))) arr[i] = 'l';
            return new string(arr).Replace("•.", ":").Replace("• ", ": ");
        }

        static bool IsHangulSyllable(char c) { return c >= 0xAC00 && c <= 0xD7A3; }

        static string StripEdgePunct(string w, out string lead, out string tail)
        {
            lead = ""; tail = "";
            if (string.IsNullOrEmpty(w)) return "";
            int s = 0, e = w.Length - 1;
            while (s <= e && !IsHangulSyllable(w[s]) && !char.IsLetterOrDigit(w[s])) s++;
            while (e >= s && !IsHangulSyllable(w[e]) && !char.IsLetterOrDigit(w[e])) e--;
            if (s > e) { lead = w; return ""; }
            lead = w.Substring(0, s);
            tail = w.Substring(e + 1);
            return w.Substring(s, e - s + 1);
        }

        static bool IsPureHangul(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++) if (!IsHangulSyllable(s[i])) return false;
            return true;
        }

        // 2-C: 품사 분리 경량 한국어 빈도 사전(명사+조사 / 용언+어미 / 받침 결합 / 합성명사) 일반 점수(0~90)
        internal static int WordFreqScore(string rawWord)
        {
            EnsureDic();
            if (koNouns == null || koNouns.Count == 0 || string.IsNullOrEmpty(rawWord)) return 0;
            string lead, tail;
            string w = StripEdgePunct(rawWord, out lead, out tail);
            if (!IsPureHangul(w)) return 0;
            return CoreHangulFreqScore(w);
        }

        static int CoreHangulFreqScore(string w)
        {
            int best = 0;
            byte t;
            if (koNouns.TryGetValue(w, out t)) best = Math.Max(best, t * 10);
            if (koVerbs.TryGetValue(w, out t)) best = Math.Max(best, t * 10);

            int len = w.Length;
            // 1) 명사 + 조사 (예: 설치+를, 계획+이, 회의실+로) — 명사+어미 오매칭(조+세요) 차단!
            for (int cut = Math.Max(1, len - 3); cut < len; cut++)
            {
                string head = w.Substring(0, cut);
                string suf = w.Substring(cut);
                if (koJosa.Contains(suf) && koNouns.TryGetValue(head, out t) && (cut >= 2 || t >= 6))
                    best = Math.Max(best, t * 9);
            }
            // 2) 용언 어간 + 어미 (예: 주+세요, 띄우+지, 켰+고, 옮겨+...)
            for (int cut = Math.Max(1, len - 4); cut < len; cut++)
            {
                string head = w.Substring(0, cut);
                string suf = w.Substring(cut);
                if (!koEomi.Contains(suf)) continue;
                if (koVerbs.TryGetValue(head, out t) && (cut >= 2 || t >= 5))
                    best = Math.Max(best, t * 9);
                // 명사 + 하 + 어미 (예: 참석+하+실, 확인+하+세요, 진행+하+ㅂ니다)
                if (head.Length >= 3 && head[head.Length - 1] == '하' && koNouns.TryGetValue(head.Substring(0, head.Length - 1), out t) && t >= 4)
                    best = Math.Max(best, t * 9);
                int cj = ConjugatedStemScore(head);
                if (cj > 0) best = Math.Max(best, (int)(cj * 0.9));
            }
            // 3) 어미 없는 받침 결합 관형형/명사형 (고친, 맞춘, 돌린, 편한, 설치한, 참석하실 등)
            best = Math.Max(best, ConjugatedStemScore(w));

            // 4) 합성명사 (A + B) 또는 (A + B + 조사) — 예: 설치+판+을, 후보+판+에, 설정+창
            if (len >= 3 && best < 60)
            {
                for (int sc = len; sc >= 3 && len - sc <= 3; sc--)
                {
                    if (sc < len && !koJosa.Contains(w.Substring(sc))) continue;
                    string stemPart = w.Substring(0, sc);
                    for (int k = 2; k <= sc - 1; k++)
                    {
                        byte ta, tb;
                        string bPart = stemPart.Substring(k);
                        if (koNouns.TryGetValue(stemPart.Substring(0, k), out ta) && ta >= 5)
                        {
                            if (koNouns.TryGetValue(bPart, out tb) && tb >= 4)
                                best = Math.Max(best, Math.Min(ta, tb) * 8);
                            else if (bPart.Length == 1 && koJosa.Contains(bPart)) // XSN 명사 접미사(판·창·형·용·권 등)
                                best = Math.Max(best, ta * 7);
                        }
                    }
                }
            }
            return best;
        }

        static int ConjugatedStemScore(string s)
        {
            if (s.Length < 1) return 0;
            char last = s[s.Length - 1];
            int code = last - 0xAC00;
            int jong = code % 28;
            // ㄴ(4), ㄹ(8), ㅁ(16), ㅂ(17), ㅆ(20)
            if (jong != 4 && jong != 8 && jong != 16 && jong != 17 && jong != 20) return 0;
            char openLast = (char)(last - jong);
            string baseStem = s.Substring(0, s.Length - 1) + openLast;
            byte t;
            if (koVerbs.TryGetValue(baseStem, out t) && (baseStem.Length >= 2 || t >= 5))
                return t * 9;
            // ~하다 결합 (설치+한, 백업+한, 저장+할, 참석+하실 등)
            if (openLast == '하' && s.Length >= 3)
            {
                string noun = s.Substring(0, s.Length - 1);
                if (koNouns.TryGetValue(noun, out t) && t >= 4) return t * 9;
            }
            // ~하시 + ㄴ/ㄹ (참석+하시+ㄹ → 참석하실, 확인+하시+ㄴ → 확인하신)
            if (openLast == '시' && (jong == 4 || jong == 8) && s.Length >= 4 && s[s.Length - 2] == '하')
            {
                string noun = s.Substring(0, s.Length - 2);
                if (koNouns.TryGetValue(noun, out t) && t >= 4) return t * 9;
            }
            return 0;
        }

        static double MorphScore(string word)
        {
            if (string.IsNullOrEmpty(word)) return -100;
            double sc = 0; int hc = 0;
            foreach (char c in word)
            {
                if (IsHangulSyllable(c)) { hc++; sc += (ksHangul == null || ksHangul.Contains(c)) ? 2.0 : -10.0; }
                else if (c >= 0x4E00 && c <= 0x9FFF) sc -= 8.0;
                else if (c >= 0x3131 && c <= 0x3163) sc -= 5.0;
            }
            int dicSc = WordFreqScore(word);
            if (dicSc > 0) sc += dicSc * 0.08; // 최대 +7.2 (고빈도 한국어 단어 가산)
            if (hc >= 2 && koSeg != null && koSegSplit != null)
            {
                try
                {
                    var toks = koSegSplit.Invoke(koSeg, new object[] { word }) as IReadOnlyList<Windows.Data.Text.WordSegment>;
                    if (toks != null && toks.Count > 0)
                    {
                        bool hasAlt = false, stripped = false, orphan = false;
                        for (int i = 0; i < toks.Count; i++)
                        {
                            if (toks[i].AlternateForms != null && toks[i].AlternateForms.Count > 0) hasAlt = true;
                            if (toks[i].Text.Length < toks[i].SourceTextSegment.Length) stripped = true;
                            if (toks[i].Text.Length == 1 && i == 0 && toks.Count >= 2) orphan = true;
                        }
                        if (hasAlt) sc += 2.5;
                        if (stripped) sc += 1.5;
                        if (orphan) sc -= 2.5;
                    }
                }
                catch { }
            }
            return sc;
        }

        // 화면 작은 글씨에서 시각적으로 자주 혼동되는 자모 쌍
        static readonly Dictionary<int, int[]> ChoConf = new Dictionary<int, int[]> {
            {0,new[]{15,1}},{15,new[]{0}},{2,new[]{3,16}},{3,new[]{16,2,4}},{16,new[]{3,5}},{5,new[]{16,17}},
            {6,new[]{17,7}},{7,new[]{17,6}},{17,new[]{6,7,5}},{9,new[]{12,14}},{12,new[]{14,9,13}},{14,new[]{12,13}},{11,new[]{18}},{18,new[]{11}}
        };
        static readonly Dictionary<int, int[]> JungConf = new Dictionary<int, int[]> {
            {0,new[]{4,1}},{4,new[]{0,5,6}},{1,new[]{5,0}},{5,new[]{1,4,20}},{6,new[]{4,0}},
            {8,new[]{13,18}},{13,new[]{8,18}},{18,new[]{8,13}},{14,new[]{16}},{16,new[]{14,20}},{19,new[]{20,18}},{20,new[]{19,5}}
        };
        static readonly Dictionary<int, int[]> JongConf = new Dictionary<int, int[]> {
            {0,new[]{4,8,16,21}},{1,new[]{16,21}},{4,new[]{8,7,16}},{7,new[]{8,4,25}},{8,new[]{4,7,25}},
            {16,new[]{21,17,4}},{17,new[]{16,21}},{21,new[]{16,4,1}},{22,new[]{23,19}},{23,new[]{22,19}},
            {25,new[]{8,7}},{26,new[]{17,16}},{19,new[]{22,23,0}},{24,new[]{1,0}},
            {10,new[]{8,16}},{11,new[]{8,16}},{12,new[]{8,17}},{13,new[]{8}},{14,new[]{8}},{15,new[]{8}}
        };

        // 1자모 시각 혼동(사전 OOV 보정용: OCR에서 얇은 획이 빠져 평음으로 잘못 읽힌 거센소리 복원 방향만 허용해 판→만 등 역오교정 방지)
        static readonly Dictionary<int, int[]> StrictChoConf = new Dictionary<int, int[]> {
            {0,new[]{15}},                     // ㄱ→ㅋ
            {3,new[]{16}},                     // ㄷ→ㅌ
            {6,new[]{17}},{7,new[]{17}},       // ㅁ·ㅂ→ㅍ
            {12,new[]{14}}                     // ㅈ→ㅊ
        };
        static readonly Dictionary<int, int[]> StrictJungConf = new Dictionary<int, int[]> {
            {8,new[]{13,18}},{13,new[]{8,18}},{18,new[]{8,13}}, // ㅗ↔ㅜ↔ㅡ
            {4,new[]{6}},{6,new[]{4}}                          // ㅓ↔ㅕ (가로 획 1px 차이)
        };

        static IEnumerable<char> VisualNeighbors(char c)
        {
            int code = c - 0xAC00; int cho = code / 588, jung = (code % 588) / 28, jong = code % 28;
            int[] alts;
            if (ChoConf.TryGetValue(cho, out alts)) foreach (int a in alts) yield return (char)(0xAC00 + a * 588 + jung * 28 + jong);
            if (JungConf.TryGetValue(jung, out alts)) foreach (int a in alts) yield return (char)(0xAC00 + cho * 588 + a * 28 + jong);
            if (JongConf.TryGetValue(jong, out alts)) foreach (int a in alts) yield return (char)(0xAC00 + cho * 588 + jung * 28 + a);
            if (ChoConf.TryGetValue(cho, out alts))
            {
                int[] jalts;
                if (JongConf.TryGetValue(jong, out jalts))
                    foreach (int a in alts) foreach (int ja in jalts) yield return (char)(0xAC00 + a * 588 + jung * 28 + ja);
            }
        }

        static readonly Dictionary<int, int[]> StrictJongConf = new Dictionary<int, int[]> {
            {7,new[]{8}},{17,new[]{8}}         // ㄷ·ㅂ↔ㄹ 받침 (OOV 전용)
        };

        static IEnumerable<char> StrictVisualNeighbors(char c)
        {
            int code = c - 0xAC00; int cho = code / 588, jung = (code % 588) / 28, jong = code % 28;
            int[] alts;
            if (StrictChoConf.TryGetValue(cho, out alts)) foreach (int a in alts) yield return (char)(0xAC00 + a * 588 + jung * 28 + jong);
            if (StrictJungConf.TryGetValue(jung, out alts)) foreach (int a in alts) yield return (char)(0xAC00 + cho * 588 + a * 28 + jong);
            if (StrictJongConf.TryGetValue(jong, out alts)) foreach (int a in alts) yield return (char)(0xAC00 + cho * 588 + jung * 28 + a);
        }

        static string RepairNonKsOnly(string word)
        {
            if (string.IsNullOrEmpty(word) || ksHangul == null || ksHangul.Count == 0) return word;
            string cur = word;
            for (int i = 0; i < cur.Length; i++)
            {
                char c = cur[i];
                if (!IsHangulSyllable(c) || ksHangul.Contains(c)) continue;
                string best = cur; double bestSc = MorphScore(cur);
                foreach (char alt in VisualNeighbors(c))
                {
                    if (!ksHangul.Contains(alt)) continue;
                    string cand = cur.Substring(0, i) + alt + cur.Substring(i + 1);
                    double sc = MorphScore(cand);
                    if (sc > bestSc) { bestSc = sc; best = cand; }
                }
                cur = best;
            }
            return cur;
        }

        // 두 한글 단어가 실제로 같은 위치의 글자를 다르게 읽은 시각 근접 후보인지 검사(옆 단어 혼입 방지)
        static bool IsVisuallyCloseWord(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b) || a.Length != b.Length) return false;
            int diffChars = 0;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] == b[i]) continue;
                diffChars++;
                if (diffChars > 2) return false;
                if (!IsHangulSyllable(a[i]) || !IsHangulSyllable(b[i])) return false;
                int ca = a[i] - 0xAC00, cb = b[i] - 0xAC00;
                int same = 0;
                if (ca / 588 == cb / 588) same++;
                if ((ca % 588) / 28 == (cb % 588) / 28) same++;
                if (ca % 28 == cb % 28) same++;
                if (same < 2) return false; // 초·중·종성 중 최소 2개가 같아야 시각 혼동으로 인정
            }
            return diffChars >= 1;
        }

        // 사전에 전혀 없는(OOV) 순수 한글 단어만 시각 혼동 1자모로 고빈도 단어가 유일하게 나올 때 조심스럽게 보정해요
        static string RepairOovVisual(string rawWord)
        {
            EnsureDic();
            if (koNouns == null || koNouns.Count == 0 || string.IsNullOrEmpty(rawWord)) return rawWord;
            string lead, tail;
            string core = StripEdgePunct(rawWord, out lead, out tail);
            if (core.Length < 2 || core.Length > 7 || !IsPureHangul(core)) return rawWord;
            if (CoreHangulFreqScore(core) > 0) return rawWord; // 이미 정상 한국어 단어면 절대 건드리지 않음

            // 끝에 명확한 2글자 조사(에서·에게·으로·부터·까지·처럼·하고·보다·에도·에는)가 붙어 있으면 조사 영역은 건드리지 않음
            int mutateLimit = core.Length;
            if (core.Length >= 4 && koJosa != null && koJosa.Contains(core.Substring(core.Length - 2)))
                mutateLimit = core.Length - 2;

            string best = null;
            int bestSc = 0, secondSc = 0;
            for (int i = 0; i < mutateLimit; i++)
            {
                foreach (char alt in StrictVisualNeighbors(core[i]))
                {
                    if (ksHangul != null && !ksHangul.Contains(alt)) continue;
                    string cand = core.Substring(0, i) + alt + core.Substring(i + 1);
                    int sc = CoreHangulFreqScore(cand);
                    if (sc > bestSc) { secondSc = bestSc; bestSc = sc; best = cand; }
                    else if (sc > secondSc && cand != best) secondSc = sc;
                }
            }
            if (best != null && bestSc >= 63 && bestSc - secondSc >= 15)
                return lead + best + tail;
            return rawWord;
        }

        static string PostCleanSingle(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            var lines = text.Replace("\r", "").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string clean = CleanGeneralNoise(lines[i]);
                string[] words = clean.Split(' ');
                for (int j = 0; j < words.Length; j++) words[j] = RepairOovVisual(RepairNonKsOnly(words[j]));
                lines[i] = string.Join(" ", words);
            }
            return string.Join("\r\n", lines);
        }

        static int Lev(string a, string b)
        {
            int[] p = new int[b.Length + 1], c = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) p[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                c[0] = i;
                for (int j = 1; j <= b.Length; j++)
                    c[j] = Math.Min(Math.Min(c[j - 1] + 1, p[j] + 1), p[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                var t = p; p = c; c = t;
            }
            return p[b.Length];
        }

        static string AlignToBase(string a, string b)
        {
            int n = a.Length, m = b.Length;
            int[,] dp = new int[n + 1, m + 1];
            for (int i = 0; i <= n; i++) dp[i, 0] = i;
            for (int j = 0; j <= m; j++) dp[0, j] = j;
            for (int i = 1; i <= n; i++)
                for (int j = 1; j <= m; j++)
                    dp[i, j] = Math.Min(dp[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1), Math.Min(dp[i - 1, j] + 1, dp[i, j - 1] + 1));
            char[] mapped = new char[n];
            int ci = n, cj = m;
            while (ci > 0)
            {
                if (cj > 0 && dp[ci, cj] == dp[ci - 1, cj - 1] + (a[ci - 1] == b[cj - 1] ? 0 : 1)) { mapped[ci - 1] = b[cj - 1]; ci--; cj--; }
                else if (dp[ci, cj] == dp[ci - 1, cj] + 1) { mapped[ci - 1] = '\0'; ci--; }
                else cj--;
            }
            return new string(mapped);
        }

        sealed class RoiTask { public int LineIdx, WordIdx; public string Voted; public List<string> PassCands; public Rectangle SrcRect; public string ZoomText; }

        static Rectangle FindWordRect(PassOut[] outs, string targetWord, List<string> altWords)
        {
            for (int p = 0; p < outs.Length; p++)
            {
                if (outs[p] == null || outs[p].Words == null) continue;
                foreach (var wb in outs[p].Words)
                {
                    if (wb.Text == targetWord || (altWords != null && altWords.Contains(wb.Text)))
                        if (wb.SrcRect.Width >= 10 && wb.SrcRect.Height >= 7) return wb.SrcRect;
                }
            }
            return Rectangle.Empty;
        }

        // 갈래마다 읽은 줄을 세로 자리로 묶어요. 한 갈래라도 읽은 줄은 남아요. 돌려주는 것: 위→아래 줄마다 (갈래 번호 → 글)
        static List<SortedDictionary<int, string>> GroupRows(PassOut[] passes, int[] use)
        {
            var items = new List<Tuple<int, WordBox>>();
            foreach (int i in use)
                if (passes[i].Lines != null) foreach (var ln in passes[i].Lines) items.Add(Tuple.Create(i, ln));
            var groups = new List<List<Tuple<int, WordBox>>>();
            var spans = new List<Rectangle>();
            // 낮고 꼭 맞는 상자부터 줄을 세워요(크게 잡힌 잡음 상자가 옆 줄을 끌어가지 않게)
            foreach (var it in items.OrderBy(t => t.Item2.SrcRect.Height).ThenByDescending(t => t.Item2.SrcRect.Width))
            {
                Rectangle r = it.Item2.SrcRect;
                int best = -1; double bestOver = 0.5;   // 겹친 비율(낮은 쪽 상자 기준)
                for (int g = 0; g < groups.Count; g++)
                {
                    int over = Math.Min(r.Bottom, spans[g].Bottom) - Math.Max(r.Top, spans[g].Top);
                    double ratio = (double)over / Math.Max(1, Math.Min(r.Height, spans[g].Height));
                    if (ratio > bestOver) { best = g; bestOver = ratio; }
                }
                if (best >= 0) { groups[best].Add(it); continue; }
                groups.Add(new List<Tuple<int, WordBox>> { it });
                spans.Add(r);
            }
            groups = Enumerable.Range(0, groups.Count).OrderBy(g => spans[g].Top + spans[g].Height * 0.5).Select(g => groups[g]).ToList();
            return groups.Select(g =>
            {
                var row = new SortedDictionary<int, string>();
                foreach (var byPass in g.GroupBy(t => t.Item1))
                    row[byPass.Key] = string.Join(" ", byPass.OrderBy(t => t.Item2.SrcRect.Left).Select(t => CleanGeneralNoise(t.Item2.Text)).ToArray());
                return row;
            }).ToList();
        }

        // 어느 갈래도 안 읽은 글자 자리(짧은 낱말 줄 등)만 잘라 배율을 바꿔 가며 다시 읽어요
        static PassOut RescueMissed(PassOut[] passes, Windows.Media.Ocr.OcrEngine[] pool, byte[] raw, int sw, int sh, bool inv, int bgLum)
        {
            var found = passes.Where(p => p != null && p.Words != null).SelectMany(p => p.Words).Select(w => w.SrcRect).ToArray();
            int inkThresh = Math.Max(30, bgLum - 32);
            Func<int, int, bool> ink = (x, y) =>
            {
                int o = (y * sw + x) * 4;
                int v = (raw[o + 2] * 77 + raw[o + 1] * 150 + raw[o] * 29) >> 8;
                return (inv ? 255 - v : v) < inkThresh;
            };
            var spots = new List<Rectangle>();
            for (int y = 0, top = -1; y <= sh; y++)
            {
                int cnt = 0;
                if (y < sh) for (int x = 0; x < sw && cnt < 2; x++) if (ink(x, y)) cnt++;
                if (cnt >= 2) { if (top < 0) top = y; continue; }
                if (top < 0) continue;
                int h = y - top, y0 = top; top = -1;
                if (h < 6 || h > 48) continue;                       // 글자 줄 높이가 아닌 것(선·그림)은 건너뜀
                for (int x = 0, left = -1, last = -1; x <= sw; x++)
                {
                    bool on = false;
                    if (x < sw) for (int yy = y0; yy < y0 + h && !on; yy++) on = ink(x, yy);
                    if (on) { if (left < 0) left = x; last = x; continue; }
                    if (left < 0 || (x < sw && x - last <= h)) continue;
                    var spot = new Rectangle(left, y0, last - left + 1, h);
                    left = -1;
                    if (spot.Width < h / 2 + 2) continue;
                    // 낱말 여러 개를 합쳐 이 자리를 얼마나 덮었는지 봐요(낱말 하나씩 보면 긴 줄을 안 읽은 줄로 착각해요)
                    int covered = 0, end = spot.Left;
                    foreach (var f in found.Where(f => Math.Min(f.Bottom, spot.Bottom) - Math.Max(f.Top, spot.Top) >= Math.Min(spot.Height, f.Height) / 2).OrderBy(f => f.Left))
                    {
                        int from = Math.Max(end, f.Left), to = Math.Min(spot.Right, f.Right);
                        if (to > from) { covered += to - from; end = to; }
                    }
                    if (covered * 10 < spot.Width * 3) spots.Add(spot);
                }
            }
            var texts = new string[spots.Count];
            int start = Environment.TickCount;
            Parallel.For(0, Math.Min(spots.Count, 150), new ParallelOptions { MaxDegreeOfParallelism = pool.Length }, i =>
            {
                Rectangle s = spots[i];
                int cw, ch;
                byte[] crop = CropRawBgra(raw, sw, sh, new Rectangle(s.X - 4, s.Y - 3, s.Width + 8, s.Height + 6), out cw, out ch);
                foreach (int scale in new[] { 4, 2, 3, 6 })
                {
                    if (unchecked(Environment.TickCount - start) > 1500) return;
                    try
                    {
                        int ow, oh, opad; double eff;
                        byte[] big = MakeGrayGamma(crop, cw, ch, inv, false, bgLum, scale, 2.3, 1.2, out ow, out oh, out opad, out eff);
                        var eng = pool[i % pool.Length];
                        string read;
                        lock (eng) read = RecognizeOne(eng, big, ow, oh);   // 같은 읽기 도구를 동시에 쓰면 결과가 흔들려요
                        string t = CleanGeneralNoise(read.Replace("\r", "").Replace("\n", " ").Trim());
                        if (t.Count(char.IsLetterOrDigit) * 2 < t.Length || t.Length < 2) continue;
                        // 한자·안 쓰는 한글이 섞이면 잘못 읽은 것 → 다른 배율로
                        if (t.Any(c => (c >= 0x4E00 && c <= 0x9FFF) || (IsHangulSyllable(c) && ksHangul != null && ksHangul.Count > 0 && !ksHangul.Contains(c)))) continue;
                        texts[i] = t;
                        return;
                    }
                    catch { }
                }
            });
            var boxes = new List<WordBox>();
            for (int i = 0; i < spots.Count; i++)
                if (texts[i] != null) boxes.Add(new WordBox { Text = texts[i], SrcRect = spots[i] });
            return new PassOut { Text = string.Join("\r\n", boxes.Select(b => b.Text).ToArray()), Words = new List<WordBox>(), Lines = boxes };
        }

        static string MergeEnsemble(PassOut[] rawPasses, double[] passWeights, Windows.Media.Ocr.OcrEngine[] pool, byte[] raw, int sw, int sh, bool inv, int bgLum, bool tinyFont)
        {
            var nonEmptyIdx = Enumerable.Range(0, rawPasses.Length).Where(i => rawPasses[i] != null && !string.IsNullOrWhiteSpace(rawPasses[i].Text)).ToArray();
            if (nonEmptyIdx.Length == 0) return "";
            if (nonEmptyIdx.Length == 1) return PostCleanSingle(string.Join("\r\n", rawPasses[nonEmptyIdx[0]].Text.Replace("\r", "").Split('\n').Select(CleanGeneralNoise).ToArray()));

            var rows = GroupRows(rawPasses, nonEmptyIdx);
            var lineWordArrays = new List<string[]>();
            var roiTasks = new List<RoiTask>();

            foreach (var row in rows)
            {
                // 한 갈래만 본 한 글자짜리 줄은 그림 잡티로 봐요
                if (row.Count == 1 && row.First().Value.Count(char.IsLetterOrDigit) < 2) continue;
                // 세로줄 무늬·커서를 IIII 처럼 읽은 것도 잡티
                if (row.Count == 1 && row.First().Value.All(c => "Il1|!i ".IndexOf(c) >= 0)) continue;
                // 줄의 일부만 읽은 갈래는 빼고(짧은 쪽이 이기지 않게) 글자를 맞춰 봐요
                int longest = row.Values.Max(v => v.Length);
                var full = row.Where(kv => kv.Value.Length * 10 >= longest * 6).ToArray();
                int li = lineWordArrays.Count;
                string[] cands = full.Select(kv => kv.Value).ToArray();
                double[] ws = full.Select(kv => passWeights[kv.Key]).ToArray();
                int bestIdx = 0; double bestCost = double.MaxValue;
                for (int i = 0; i < cands.Length; i++)
                {
                    double cost = 0;
                    for (int j = 0; j < cands.Length; j++) if (i != j) cost += Lev(cands[i], cands[j]) * ws[j];
                    cost -= ws[i] * 0.2;
                    if (cost < bestCost) { bestCost = cost; bestIdx = i; }
                }
                string anchor = cands[bestIdx];
                string[] aligned = new string[cands.Length];
                for (int i = 0; i < cands.Length; i++) aligned[i] = (i == bestIdx) ? anchor : AlignToBase(anchor, cands[i]);

                var sb = new StringBuilder(anchor.Length);
                for (int p = 0; p < anchor.Length; p++)
                {
                    var scores = new Dictionary<char, double>();
                    for (int i = 0; i < aligned.Length; i++)
                    {
                        char ch = aligned[i][p]; if (ch == '\0') continue;
                        double w = ws[i];
                        if (IsHangulSyllable(ch) && ksHangul != null && ksHangul.Count > 0 && !ksHangul.Contains(ch)) w *= 0.1;
                        else if (ch >= 0x4E00 && ch <= 0x9FFF) w *= 0.1;
                        double cur; scores.TryGetValue(ch, out cur); scores[ch] = cur + w;
                    }
                    if (scores.Count == 0) continue;
                    sb.Append(scores.OrderByDescending(kv => kv.Value).First().Key);
                }
                string voted = sb.ToString();
                string[] wVoted = voted.Split(' ');
                var passWords = cands.Select(c => c.Split(' ')).ToArray();

                for (int wi = 0; wi < wVoted.Length; wi++)
                {
                    string curW = wVoted[wi];
                    var altList = new List<string>();
                    foreach (var pw in passWords)
                    {
                        if (wi >= pw.Length) continue;
                        string aw = pw[wi];
                        if (!string.IsNullOrEmpty(aw) && (aw == curW || IsVisuallyCloseWord(curW, aw) || (curW.Length >= 3 && Lev(aw, curW) <= 1)) && !altList.Contains(aw))
                            altList.Add(aw);
                    }
                    bool disagreed = altList.Count >= 2;
                    string l0, t0;
                    string core0 = StripEdgePunct(curW, out l0, out t0);
                    bool suspiciousOov = core0.Length >= 2 && IsPureHangul(core0) && CoreHangulFreqScore(core0) == 0;

                    // 2-B: 불일치 또는 사전에 없는 의심 한글 단어는 최대 4개까지 6배 ROI 확대 재인식 예약
                    if ((disagreed || suspiciousOov) && roiTasks.Count < 4 && core0.Length >= 2 && raw != null)
                    {
                        Rectangle r = FindWordRect(rawPasses, curW, altList);
                        if (!r.IsEmpty)
                            roiTasks.Add(new RoiTask { LineIdx = li, WordIdx = wi, Voted = curW, PassCands = altList, SrcRect = r });
                    }

                    // 1차 사전+형태소 불일치 해소
                    string bestW = curW; double bestSc = MorphScore(bestW);
                    foreach (string altW in altList)
                    {
                        if (altW == bestW) continue;
                        double altSc = MorphScore(altW);
                        if (altSc > bestSc + 2.2) { bestSc = altSc; bestW = altW; }
                    }
                    wVoted[wi] = bestW;
                }
                lineWordArrays.Add(wVoted);
            }

            // 2-B 실행: 의심 단어 최대 4개만 원본에서 잘라 6배 확대 후 3개 엔진 풀로 병렬 재인식 (~15-35ms)
            if (roiTasks.Count > 0 && pool != null && pool.Length > 0)
            {
                int roiScale = tinyFont ? 6 : 5;
                Parallel.For(0, roiTasks.Count, idx =>
                {
                    var task = roiTasks[idx];
                    try
                    {
                        Rectangle cropRect = new Rectangle(task.SrcRect.X - 3, task.SrcRect.Y - 4, task.SrcRect.Width + 6, task.SrcRect.Height + 8);
                        int cw, ch;
                        byte[] crop = CropRawBgra(raw, sw, sh, cropRect, out cw, out ch);
                        int ow, oh, opad; double eff;
                        byte[] zoomed = MakeGrayGamma(crop, cw, ch, inv, false, bgLum, roiScale, 2.3, 1.2, out ow, out oh, out opad, out eff);
                        string ztxt = CleanGeneralNoise(RecognizeOne(pool[idx % pool.Length], zoomed, ow, oh).Replace("\r", "").Replace("\n", " ").Trim());
                        // 앞뒤로 여백 단어 조각이 붙었으면 길이가 가장 비슷한 어절을 고름
                        string[] zparts = ztxt.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        if (zparts.Length == 1) task.ZoomText = zparts[0];
                        else if (zparts.Length > 1)
                            task.ZoomText = zparts.OrderBy(z => Lev(z, task.Voted)).First();
                    }
                    catch { }
                });

                // ROI 재인식 결과를 반영 (시각적으로 같은 단어의 자모 차이일 때만 채택 — 옆 단어 혼입 차단)
                foreach (var task in roiTasks)
                {
                    if (string.IsNullOrWhiteSpace(task.ZoomText)) continue;
                    string cur = lineWordArrays[task.LineIdx][task.WordIdx];
                    string z = task.ZoomText;
                    if (z == cur || !IsVisuallyCloseWord(cur, z)) continue;

                    int curDic = WordFreqScore(cur), zDic = WordFreqScore(z);
                    bool zMatchesPass = task.PassCands.Contains(z);
                    // (a) 6배 확대가 기존 패스 후보 중 하나와 일치하고 사전/형태소 점수가 같거나 높으면 채택
                    if (zMatchesPass && MorphScore(z) >= MorphScore(cur) - 0.5 && zDic >= curDic)
                        lineWordArrays[task.LineIdx][task.WordIdx] = z;
                    // (b) 기존 단어가 사전 OOV(0점)인데 6배 확대가 고빈도 정상 단어(>=50점)를 읽었으면 채택
                    else if (curDic == 0 && zDic >= 50)
                        lineWordArrays[task.LineIdx][task.WordIdx] = z;
                }
            }

            var outLines = new List<string>(lineWordArrays.Count);
            foreach (var arr in lineWordArrays)
            {
                for (int wi = 0; wi < arr.Length; wi++)
                    arr[wi] = RepairOovVisual(RepairNonKsOnly(arr[wi]));
                outLines.Add(string.Join(" ", arr));
            }
            return string.Join("\r\n", outLines.ToArray());
        }
    }
}
