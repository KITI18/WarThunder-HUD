// WT HUD - War Thunder 그래픽 HUD 오버레이 (127.0.0.1:8111 데이터 사용)
// 빌드: build.bat 실행 (윈도우 기본 C# 컴파일러 사용)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace WtHud
{
    static class N
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_TOPMOST = 0x8,
                         WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x8000000;

        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vKey);
        [StructLayout(LayoutKind.Sequential)] public struct CURSORINFO { public int cbSize; public int flags; public IntPtr hCursor; public int x, y; }
        [StructLayout(LayoutKind.Sequential)] public struct CLIPRECT { public int L, T, R, B; }
        [DllImport("user32.dll")] public static extern bool GetCursorInfo(ref CURSORINFO ci);
        [DllImport("user32.dll")] public static extern bool GetClipCursor(out CLIPRECT r);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint p);
        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER { public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant; }
        [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, IntPtr pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int idx);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int idx, int v);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern IntPtr GetTopWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out CLIPRECT r);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);

        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int x, y; }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
    }

    // ---------------- 게임 데이터 ----------------
    class HudData
    {
        public bool Valid, Connected, InMission, Dead;
        public double Ias = double.NaN, Tas = double.NaN, Alt = double.NaN, Mach = double.NaN, Aoa = double.NaN,
                      G = double.NaN, Vy = double.NaN, Fuel = double.NaN, Thr = double.NaN;
        public double Hdg = double.NaN, FuelTime = double.NaN, RangeKm = double.NaN, AbTime = double.NaN;
        // 미니맵에 보이는 적기: 내 기수 기준 방향(도, 시계방향) / 거리(km)
        public List<KeyValuePair<double, double>> Enemies = new List<KeyValuePair<double, double>>();
        // 게임이 준 값 그대로 (state / indicators), 그리고 계산한 값
        public Dictionary<string, double> Raw = new Dictionary<string, double>(), RawInd = new Dictionary<string, double>();
        public double Accel = double.NaN, Sep = double.NaN;
        // RWR 화면에서 읽은 미사일 방향 (내 기수 기준, 시계방향 도). 거리는 알 수 없음
        public List<double> Missiles = new List<double>();
        public List<double> MissileR = new List<double>();   // 거리 비율 0(가까움)~1(멂)
        public List<double> MissileAge = new List<double>(); // 마지막으로 본 뒤 초
        // RWR에 뜬 적기(레이더를 켠 적) 방향. 거리는 알 수 없음
        public List<double> RwrPlanes = new List<double>();
        // 레이더로 잡아 추적 중인 표적: {방향°, 거리 km, 마지막으로 본 뒤 지난 초}
        public List<double[]> Radar = new List<double[]>(); // {방향°, 거리 km, 안 보인 지 초, 락온이면 1}
        public string VType = "";                            // 기체 이름 (게임 정보의 type)
        // 내 위치 (지도, m. 아래쪽이 +y)
        public double PosX = double.NaN, PosY = double.NaN;
        // 가장 가까운 아군 비행장: 거리(km), 내 기수 기준 방향(도)
        public double HomeKm = double.NaN, HomeBrg = double.NaN;
        public List<double[]> Homes = new List<double[]>();   // 아군 비행장 전부: {거리 km, 방향°}
        public List<double[]> FoeBases = new List<double[]>(); // 적 비행장 전부: {거리 km, 방향°} (세 번째 값 1 = 미니베이스)
        // 미니베이스: 지도에 비행장으로 나오지만 활주로가 800 m보다 짧은 작은 기지. 귀환 계산에는 안 씀
        public static bool IsMini(double[] b) { return b.Length > 2 && b[2] > 0; }
        public static bool Taken(double[] b) { return b.Length > 3 && b[3] > 0; }   // 미베: 아군이 나보다 가까움
        // 락온 표적이 게임 TWS 화면에서 있는 자리: 방위(-70~70°), 거리(km). 락온 없으면 NaN
        public double LockScopeAz = double.NaN, LockScopeKm = double.NaN;

        public static HudData Sample()
        {
            HudData d = new HudData();
            d.Valid = true; d.Ias = 650; d.Tas = 720; d.Alt = 3000; d.Mach = 0.62; d.Aoa = 4.2; d.G = 1.3;
            d.Vy = 12; d.Fuel = 1800; d.Thr = 100; d.Accel = 1.2; d.Sep = 45;
            d.Raw["H, m"] = 3000; d.Raw["TAS, km/h"] = 720; d.Raw["IAS, km/h"] = 650; d.Raw["M"] = 0.62; d.Raw["AoA, deg"] = 4.2; d.Raw["AoS, deg"] = 0.1;
            d.Raw["Ny"] = 1.3; d.Raw["Vy, m/s"] = 12; d.Raw["Wx, deg/s"] = 3; d.Raw["Mfuel, kg"] = 1800; d.Raw["Mfuel0, kg"] = 4500; d.Raw["throttle 1, %"] = 100;
            d.Raw["RPM 1"] = 8500; d.Raw["thrust 1, kgs"] = 5000; d.Raw["thrust 2, kgs"] = 5000; d.Hdg = 240; d.FuelTime = 754; d.RangeKm = 151; d.AbTime = 190;
            d.Enemies.Add(new KeyValuePair<double, double>(40, 4.2));
            d.Enemies.Add(new KeyValuePair<double, double>(220, 11));
            d.Enemies.Add(new KeyValuePair<double, double>(95, 18));
            d.Missiles.Add(140); d.MissileR.Add(0.55); d.MissileAge.Add(0);
            d.RwrPlanes.Add(15); d.RwrPlanes.Add(300);
            d.VType = "rafale_c_f3";
            d.HomeKm = 46; d.HomeBrg = 200;
            d.Homes.Add(new double[] { 46, 200 }); d.Homes.Add(new double[] { 71, 150 }); d.FoeBases.Add(new double[] { 88, 20 }); d.FoeBases.Add(new double[] { 28, 255, 1 });
            d.LockScopeAz = -15; d.LockScopeKm = 47.3;
            d.Radar.Add(new double[] { 345, 47.3, 0, 1 }); d.Radar.Add(new double[] { 330, 52, 0 }); d.Radar.Add(new double[] { 20, 61, 12 }); d.Radar.Add(new double[] { 300, 18, 0 }); d.Radar.Add(new double[] { 60, 33, 0 });
            return d;
        }
    }

    // ---------------- RWR 미사일 읽기 ----------------
    // 게임 화면 왼쪽의 RWR 원 안에서 흰색 "MSL" 글자를 찾아 미사일이 오는 방향을 알아냄.
    // 게임 정보(8111)에는 미사일·RWR이 없어서 화면을 읽음. 3인칭 시점의 RWR 위치에 맞춰져 있음.
    class RwrReader
    {
        public volatile bool Active;          // 비행 중이고 게임 화면이 앞에 있을 때만 읽음
        public int AreaX = 45, AreaY = 540, AreaSize = 440; // 읽을 영역 (RWR 원 중심 = 영역 가운데)
        public long LastScanMs;
        public volatile bool RadarOn;
        public volatile bool CursorOn;   // TWS 확대용 커서 찾기 (확대 항목을 없애서 꺼 둠)
        public int RX = 2009, RY = 672, RW = 415, RH = 404;
        public double RangeKm = 74;
        public volatile float SpanDeg = 70;   // 레이더 화면 좌우 끝 각도 (기체마다 다름)
        List<double[]> radar = new List<double[]>();
        int radarSeq; bool radarOk;
        double lockKm = double.NaN; long lockAt = -100000, lastLockScan = -100000;
        int[,] fullBuf;
        readonly List<double[]> lockHist = new List<double[]>();

        PointF cursorPt, circlePt; long cursorAt = -100000, circleAt = -100000;
        // 락온 표적 동그라미 자리(화면 좌표)와 그 뒤 지난 ms
        public void GetCircle(out PointF p, out long ageMs)
        {
            lock (lk) { p = new PointF(RX + circlePt.X, RY + circlePt.Y); ageMs = sw.ElapsedMilliseconds - circleAt; }
        }
        // TWS 커서 "| |" 자리(화면 좌표)와 그 뒤 지난 ms
        public void GetCursor(out PointF p, out long ageMs)
        {
            lock (lk) { p = new PointF(RX + cursorPt.X, RY + cursorPt.Y); ageMs = sw.ElapsedMilliseconds - cursorAt; }
        }

        // 마지막으로 읽은 락온 거리와 그 뒤 지난 ms (락온이 없으면 NaN)
        public void GetLock(out double km, out long ageMs)
        {
            lock (lk) { km = lockKm; ageMs = sw.ElapsedMilliseconds - lockAt; }
        }

        // 최근 레이더 화면에서 찾은 표적 (seq가 바뀌면 새 것)
        public List<double[]> GetRadar(out int seq, out bool ok)
        {
            lock (lk) { seq = radarSeq; ok = radarOk; return radar; }
        }
        readonly object lk = new object();
        readonly List<double[]> tracks = new List<double[]>(); // 미사일 [방향°, 마지막으로 본 시각 ms]
        readonly List<double[]> ptracks = new List<double[]>(); // RWR 적기 [방향°, 마지막으로 본 시각 ms]
        readonly Stopwatch sw = Stopwatch.StartNew();

        // 2026-12-11 저장 화면에서 뽑은 "MSL" 글자 모양 (42 x 20)
        static readonly string[] TplRows = {
            ".#........#...............................",
            "####.....###.....#######.......###........",
            "####....####....#########......###........",
            "#####...####...###########.....###........",
            "#####...####...###.....###.....###........",
            "#####..#####...###.....###.....###........",
            "######.######..###......##.....###........",
            "######.#####....###............###........",
            "###.#####.##....#####..........###........",
            "###.####..##.....#####.........###........",
            "###.####..###......#####.......###........",
            "###.####.####.......#####......###........",
            "###..##..####.........####.....###........",
            "###......####...#......###.....###........",
            "###......###...###.....####....###........",
            "###......###...####....####....###........",
            "###......####..####....###.....###........",
            "###......###....##########.....##########.",
            "###.......###....#########.....###########",
            "###.......###.....#####........###########" };
        static readonly bool[,] Tpl, TplD;
        static readonly int TW, TH, TN;

        static RwrReader()
        {
            TW = TplRows[0].Length; TH = TplRows.Length;
            Tpl = new bool[TW, TH];
            for (int y = 0; y < TH; y++) for (int x = 0; x < TW; x++) if (TplRows[y][x] == '#') { Tpl[x, y] = true; TN++; }
            TplD = Dilate(Tpl, TW, TH);
        }

        public void Start()
        {
            Thread t = new Thread(Loop);
            t.IsBackground = true;
            t.Priority = ThreadPriority.BelowNormal;
            t.Start();
            Thread c = new Thread(CopyLoop);
            c.IsBackground = true;
            c.Start();
        }

        // RWR 화면 복사 전용: 다른 읽기(레이더·락온 거리)와 따로 약 30장/초
        public bool NeedFind;   // 미사일 글자 찾기가 필요한 기능이 켜져 있을 때만 true
        void CopyLoop()
        {
            while (true)
            {
                try
                {
                    if (!Active || !MirrorOn) { Thread.Sleep(100); continue; }
                    long t0 = sw.ElapsedMilliseconds;
                    int S = AreaSize;
                    Bitmap mb = new Bitmap(S, S, PixelFormat.Format32bppArgb);
                    using (Bitmap b = new Bitmap(S, S, PixelFormat.Format24bppRgb))
                    {
                        using (Graphics g = Graphics.FromImage(b)) App.CopyRef(g, AreaX, AreaY, S, S);
                        BitmapData bd = b.LockBits(new Rectangle(0, 0, S, S), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                        byte[] buf = new byte[bd.Stride * S];
                        Marshal.Copy(bd.Scan0, buf, 0, buf.Length);
                        int stride = bd.Stride;
                        b.UnlockBits(bd);
                        int[] px = new int[S * S]; float R0 = S * 0.43f + 6, half = S / 2f;
                        int a0 = Math.Max(0, Math.Min(255, MirrorAlpha * 255 / 100));
                        for (int y = 0; y < S; y++)
                            for (int x = 0; x < S; x++)
                            {
                                float dx = x + 0.5f - half, dy = y + 0.5f - half; double d = Math.Sqrt(dx * dx + dy * dy);
                                if (d > R0) continue;
                                int al = d > R0 - 6 ? (int)(a0 * (R0 - d) / 6) : a0;
                                int i = y * stride + x * 3;
                                px[y * S + x] = (al << 24) | (buf[i + 2] << 16) | (buf[i + 1] << 8) | buf[i];
                            }
                        BitmapData md = mb.LockBits(new Rectangle(0, 0, S, S), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                        for (int y = 0; y < S; y++) Marshal.Copy(px, y * S, new IntPtr(md.Scan0.ToInt64() + (long)y * md.Stride), S);
                        mb.UnlockBits(md);
                    }
                    lock (lk) { if (rawMirror != null) rawMirror.Dispose(); rawMirror = mb; mirrorAt = sw.ElapsedMilliseconds; MirrorSeq++; }
                    int wait = 33 - (int)(sw.ElapsedMilliseconds - t0);
                    Thread.Sleep(Math.Max(5, wait));
                }
                catch (Exception ex) { Program.Log(ex); Thread.Sleep(1000); }
            }
        }

        // 지금 보이는 미사일 방향들 (내 기수 기준, 시계방향 도)
        // 미사일: {방향°, 거리 비율(0 = RWR 가운데 = 가까움, 1 = 바깥 = 멂), 마지막으로 본 뒤 ms}
        public List<double[]> Get()
        {
            List<double[]> l = new List<double[]>();
            long now = sw.ElapsedMilliseconds;
            lock (lk) foreach (double[] t in tracks) l.Add(new double[] { t[0], t[2], now - t[1] });
            return l;
        }

        // RWR에 뜬 적기(레이더를 켠 적) 방향들
        public List<double> GetPlanes()
        {
            List<double> l = new List<double>();
            lock (lk) foreach (double[] t in ptracks) l.Add(t[0]);
            return l;
        }

        // 스캔마다 찾은 미사일 {방향, 거리비율} 을 그 순간 시각(Environment.TickCount)과 함께 모아 둠 → App에서 지도 기준으로 추적
        readonly List<KeyValuePair<int, List<double[]>>> scanQ = new List<KeyValuePair<int, List<double[]>>>();
        public List<KeyValuePair<int, List<double[]>>> TakeScans()
        {
            lock (lk)
            {
                List<KeyValuePair<int, List<double[]>>> l = new List<KeyValuePair<int, List<double[]>>>(scanQ);
                scanQ.Clear();
                return l;
            }
        }

        // ---- RWR 그대로 겹치기 ----
        // 게임 RWR에서 밝은 글자 획(MSL, J16, 표적 원 등)만 뽑아 투명 그림으로 만들어 둠 → 링 안에 그대로 크게 그림.
        // 방향·거리를 계산하지 않으므로 게임 RWR과 똑같은 자리에 나옴.
        public bool MirrorOn;
        List<MirrorPatch> mirror; int mirrorS; long mirrorAt = -100000; public int MirrorSeq;
        Bitmap rawMirror; public int MirrorAlpha = 90; public float MirrorScale = 1f;
        public float MirrorRadius { get { return (AreaSize * 0.43f + 6) * MirrorScale; } }
        public bool MirrorFresh { get { lock (lk) return MirrorOn && rawMirror != null && sw.ElapsedMilliseconds - mirrorAt <= 700; } }
        // 복사한 RWR 그림을 dst 네모 안에 그림 (최근 0.7초 안의 그림이 없으면 false)
        public bool DrawRaw(Graphics g, RectangleF dst)
        {
            lock (lk)
            {
                if (!MirrorOn || rawMirror == null || sw.ElapsedMilliseconds - mirrorAt > 700) return false;
                float k = Math.Min(dst.Width, dst.Height) / (2 * (AreaSize * 0.43f + 6));
                float w = rawMirror.Width * k;
                InterpolationMode im = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(rawMirror, new RectangleF(dst.X + dst.Width / 2 - w / 2, dst.Y + dst.Height / 2 - w / 2, w, w));
                g.InterpolationMode = im;
                return true;
            }
        }

        public bool DrawMirror(Graphics g, float cx, float cy, float r)
        {
            lock (lk)
            {
                if (rawMirror == null || sw.ElapsedMilliseconds - mirrorAt > 700) return false;
                // 게임 RWR 그림을 링 가운데에 그대로 (크기 배율만 적용)
                float w = rawMirror.Width * MirrorScale;
                InterpolationMode im = g.InterpolationMode;
                g.InterpolationMode = MirrorScale == 1f ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
                g.DrawImage(rawMirror, new RectangleF((float)Math.Round(cx - w / 2), (float)Math.Round(cy - w / 2), w, w));
                g.InterpolationMode = im;
                return true;
            }
        }

        public static List<MirrorPatch> MakeMirror(int[,] l, int S, List<double[]> msl)
        {
            // 글자 획 = 아주 밝고(205 이상) 주변 21x21 평균보다 22 이상 밝은 점 (미사일 찾기와 같은 기준)
            long[,] ii = new long[S + 1, S + 1];
            for (int y = 0; y < S; y++) { long row = 0; for (int x = 0; x < S; x++) { row += l[x, y]; ii[x + 1, y + 1] = ii[x + 1, y] + row; } }
            bool[,] m = new bool[S, S];
            float rwrR = S * 0.43f + 3, half = S / 2f;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    if (l[x, y] < 150) continue;
                    float dx = x - half, dy = y - half;
                    if (dx * dx + dy * dy > rwrR * rwrR) continue;
                    int x0 = Math.Max(0, x - 10), y0 = Math.Max(0, y - 10), x1 = Math.Min(S, x + 11), y1 = Math.Min(S, y + 11);
                    long s = ii[x1, y1] - ii[x0, y1] - ii[x1, y0] + ii[x0, y0];
                    if (l[x, y] - (double)s / ((x1 - x0) * (y1 - y0)) >= 22) m[x, y] = true;
                }
            // 붙어 있는 획 묶음을 모은 뒤, 글자 모양만 남김 (밝은 땅·눈·구름 무늬 거르기):
            //  글자 = 높이 16~23px, 너비 3~20px. 같은 높이 글자가 2개 이상 옆으로 나란히 있어야 단어로 인정.
            //  원(표적 표시) = 지름 28~64px 고리 모양이고, 안에 인정된 단어가 있을 때만.
            int[,] lab = new int[S, S]; bool[,] keep = new bool[S, S];
            Stack<int> st = new Stack<int>(); List<int[]> box = new List<int[]>(); List<List<int>> cp = new List<List<int>>();
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    if (!m[x, y] || lab[x, y] != 0) continue;
                    List<int> pts = new List<int>(); int bx0 = x, bx1 = x, by0 = y, by1 = y;
                    st.Push(y * S + x); lab[x, y] = cp.Count + 1;
                    while (st.Count > 0)
                    {
                        int p = st.Pop(), px = p % S, py = p / S; pts.Add(p);
                        if (px < bx0) bx0 = px; if (px > bx1) bx1 = px; if (py < by0) by0 = py; if (py > by1) by1 = py;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int qx = px + dx, qy = py + dy;
                                if (qx < 0 || qy < 0 || qx >= S || qy >= S || !m[qx, qy] || lab[qx, qy] != 0) continue;
                                lab[qx, qy] = cp.Count + 1; st.Push(qy * S + qx);
                            }
                    }
                    cp.Add(pts); box.Add(new int[] { bx0, by0, bx1 - bx0 + 1, by1 - by0 + 1, pts.Count });
                }
            int nc = cp.Count; bool[] letter = new bool[nc], ok = new bool[nc];
            for (int i = 0; i < nc; i++)
            {
                int[] q = box[i];
                letter[i] = q[3] >= 16 && q[3] <= 23 && q[2] >= 3 && q[2] <= 20 && q[4] >= 20 && q[4] <= q[2] * q[3] * 0.8;
            }
            for (int i = 0; i < nc; i++)
            {
                if (!letter[i]) continue;
                for (int j = 0; j < nc; j++)
                {
                    if (j == i || !letter[j]) continue;
                    int[] p = box[i], q = box[j];
                    if (Math.Abs(p[1] - q[1]) > 3 || Math.Abs(p[3] - q[3]) > 3) continue;
                    int gap = q[0] >= p[0] ? q[0] - (p[0] + p[2]) : p[0] - (q[0] + q[2]);
                    if (gap >= -2 && gap <= 9) { ok[i] = true; break; }
                }
            }
            for (int i = 0; i < nc; i++)
            {
                int[] q = box[i];
                if (ok[i] || q[2] < 28 || q[2] > 64 || q[3] < 28 || q[3] > 64 || Math.Abs(q[2] - q[3]) > 10 || q[4] > q[2] * q[3] * 0.35) continue;
                for (int j = 0; j < nc; j++)
                {
                    if (!ok[j]) continue;
                    int[] w = box[j]; int mx = w[0] + w[2] / 2, my = w[1] + w[3] / 2;
                    if (mx > q[0] && mx < q[0] + q[2] && my > q[1] && my < q[1] + q[3]) { ok[i] = true; break; }
                }
            }
            // 단어(같은 줄에 나란한 글자)마다, 원마다 따로 작은 그림을 만듦 → 게임에서 겹친 표시도 링에서는 넓게 벌어져 따로 보임
            int[] par = new int[nc]; for (int i = 0; i < nc; i++) par[i] = i;
            for (int i = 0; i < nc; i++)
            {
                if (!ok[i] || !letter[i]) continue;
                for (int j = i + 1; j < nc; j++)
                {
                    if (!ok[j] || !letter[j]) continue;
                    int[] p = box[i], q = box[j];
                    if (Math.Abs(p[1] - q[1]) > 3 || Math.Abs(p[3] - q[3]) > 3) continue;
                    int gap = q[0] >= p[0] ? q[0] - (p[0] + p[2]) : p[0] - (q[0] + q[2]);
                    if (gap < -2 || gap > 9) continue;
                    int ri = i, rj = j; while (par[ri] != ri) ri = par[ri]; while (par[rj] != rj) rj = par[rj];
                    if (ri != rj) par[rj] = ri;
                }
            }
            Dictionary<int, List<int>> grp = new Dictionary<int, List<int>>();
            for (int i = 0; i < nc; i++)
            {
                if (!ok[i]) continue;
                int ri = i; while (par[ri] != ri) ri = par[ri];
                List<int> lst; if (!grp.TryGetValue(ri, out lst)) { lst = new List<int>(); grp[ri] = lst; }
                lst.Add(i);
            }
            List<MirrorPatch> outp = new List<MirrorPatch>();
            foreach (List<int> lst in grp.Values)
            {
                int x0 = S, y0 = S, x1 = 0, y1 = 0;
                foreach (int i in lst) { int[] q = box[i]; x0 = Math.Min(x0, q[0]); y0 = Math.Min(y0, q[1]); x1 = Math.Max(x1, q[0] + q[2]); y1 = Math.Max(y1, q[1] + q[3]); }
                bool isM = false;
                if (letter[lst[0]])
                    foreach (double[] a in msl)
                    {
                        if (a.Length <= 4) continue;
                        double mx = a[3] + TW / 2.0, my = a[4] + TH / 2.0;
                        if (mx >= x0 && mx <= x1 && my >= y0 && my <= y1) { isM = true; break; }
                    }
                int w = x1 - x0 + 2, h = y1 - y0 + 2;   // 테두리 1px 여유
                int[] px = new int[w * h]; bool[] on = new bool[w * h];
                int col = isM ? 0xFF3C3C : 0xFFFFFF;
                foreach (int i in lst)
                    foreach (int p in cp[i])
                    {
                        int x = p % S, y = p / S, k = (y - y0 + 1) * w + (x - x0 + 1);
                        int al = Math.Max(90, Math.Min(255, (l[x, y] - 120) * 2));   // 흐린 신호는 흐리게
                        px[k] = (al << 24) | col; on[k] = true;
                    }
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        if (on[y * w + x]) continue;
                        bool near = false;
                        for (int dy = -1; dy <= 1 && !near; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int qx = x + dx, qy = y + dy;
                                if (qx >= 0 && qy >= 0 && qx < w && qy < h && on[qy * w + qx]) { near = true; break; }
                            }
                        if (near) px[y * w + x] = unchecked((int)0xB4000000);
                    }
                Bitmap bm = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                BitmapData bd = bm.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                for (int y = 0; y < h; y++) Marshal.Copy(px, y * w, new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), w);
                bm.UnlockBits(bd);
                MirrorPatch mp = new MirrorPatch(); mp.Cx = x0 - 1 + w / 2f; mp.Cy = y0 - 1 + h / 2f; mp.B = bm; mp.IsMsl = isM;
                outp.Add(mp);
            }
            return outp;
        }

        public class MirrorPatch { public float Cx, Cy; public Bitmap B; public bool IsMsl; }

        // 작은 그림들을 링에 그림: 위치만 링 크기에 맞게 옮기고 크기는 그대로 (원은 아래, 글자는 위)
        public static void DrawPatches(Graphics g, List<MirrorPatch> ps, int S, float cx, float cy, float r)
        {
            float k = r / (S * 0.43f), h0 = S / 2f;
            for (int pass = 0; pass < 3; pass++)
                foreach (MirrorPatch p in ps)
                {
                    bool circle = p.B.Height > 26;
                    if ((circle ? 0 : p.IsMsl ? 2 : 1) != pass) continue;
                    int dx = (int)Math.Round(cx + (p.Cx - h0) * k - p.B.Width / 2f), dy = (int)Math.Round(cy + (p.Cy - h0) * k - p.B.Height / 2f);
                    g.DrawImageUnscaled(p.B, dx, dy);
                }
        }

        public static void MirrorFile(string file, string outFile)
        {
            using (Bitmap src = new Bitmap(file))
            {
                int S = src.Width; int[,] l = new int[S, S];
                for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { Color c = src.GetPixel(x, y); l[x, y] = (c.B * 114 + c.G * 587 + c.R * 299) / 1000; }
                List<double> pl;
                List<MirrorPatch> ps = MakeMirror(l, S, Find(l, S, out pl));
                using (Bitmap v = new Bitmap(900, 900))
                using (Graphics g = Graphics.FromImage(v))
                {
                    // 시험 그림: 원본 RWR을 링 크기(반지름 395)로 늘려 흐리게 깔고, 실제와 같은 방법으로 그림
                    float k = 395f / (S * 0.43f);
                    g.DrawImage(src, new RectangleF(450 - S / 2f * k, 450 - S / 2f * k, S * k, S * k));
                    using (SolidBrush dim = new SolidBrush(Color.FromArgb(150, 20, 20, 20))) g.FillRectangle(dim, 0, 0, 900, 900);
                    DrawPatches(g, ps, S, 450, 450, 395);
                    v.Save(outFile, ImageFormat.Png);
                }
                foreach (MirrorPatch p in ps) p.B.Dispose();
            }
        }
        public bool DebugSave;        long lastDbgSave = -100000; int dbgSaved;

        static void UpdateM(List<double[]> tr, List<double[]> found, long now, double match, long hold)
        {
            foreach (double[] a in found)
            {
                double[] best = null; double bd = match;
                foreach (double[] t in tr) { double df = AngDiff(t[0], a[0]); if (df < bd) { bd = df; best = t; } }
                if (best != null) { best[0] = a[0]; best[1] = now; best[2] = a[1]; }
                else tr.Add(new double[] { a[0], now, a[1] });
            }
            tr.RemoveAll(delegate (double[] t) { return now - t[1] > hold; });
        }

        static void Update(List<double[]> tr, List<double> found, long now, double match, long hold)
        {
            foreach (double a in found)
            {
                double[] best = null; double bd = match;
                foreach (double[] t in tr) { double df = AngDiff(t[0], a); if (df < bd) { bd = df; best = t; } }
                if (best != null) { best[0] = a; best[1] = now; }
                else tr.Add(new double[] { a, now });
            }
            tr.RemoveAll(delegate (double[] t) { return now - t[1] > hold; });
        }

        void Loop()
        {
            while (true)
            {
                try
                {
                    if (!Active)
                    {
                        lock (lk) { tracks.Clear(); ptracks.Clear(); scanQ.Clear(); }
                        Thread.Sleep(200);
                        continue;
                    }
                    long t0 = sw.ElapsedMilliseconds;
                    List<double> planes = new List<double>();
                    List<double[]> found = NeedFind ? Scan(out planes) : new List<double[]>();
                    long now = sw.ElapsedMilliseconds;
                    LastScanMs = now - t0;
                    if (RadarOn)
                    {
                        bool ok;
                        int[,] lum = RadarScope.Grab(RX, RY, RW, RH);
                        List<double[]> rd = RadarScope.Find(lum, RangeKm, SpanDeg, out ok);
                        PointF cp = PointF.Empty, op = PointF.Empty; bool cok = ok && CursorOn && RadarScope.FindCursor(lum, out cp), ook = ok && CursorOn && RadarScope.FindCircle(lum, out op);
                        lock (lk)
                        {
                            radar = rd; radarOk = ok; radarSeq++;
                            if (cok) { cursorPt = cp; cursorAt = sw.ElapsedMilliseconds; }
                            if (ook) { circlePt = op; circleAt = sw.ElapsedMilliseconds; }
                        }
                        // 락온 상자는 화면 어디든 나올 수 있어서 전체 화면을 0.3초마다 봄
                        if (now - lastLockScan >= 300)
                        {
                            lastLockScan = now;
                            Rectangle sb = Screen.PrimaryScreen.Bounds;
                            fullBuf = LockReader.Fill(fullBuf, sb.Width, sb.Height);
                            Point lc;
                            double km = LockReader.Find(fullBuf, sb.Width, sb.Height, out lc);
                            if (!double.IsNaN(km))
                            {
                                // 숫자를 가끔 잘못 읽으므로(5↔6) 최근 3번의 가운데 값을 씀
                                long tn = sw.ElapsedMilliseconds;
                                lockHist.Add(new double[] { km, tn });
                                lockHist.RemoveAll(delegate (double[] h) { return tn - h[1] > 2000; });
                                while (lockHist.Count > 3) lockHist.RemoveAt(0);
                                List<double> vals = new List<double>();
                                foreach (double[] h in lockHist) vals.Add(h[0]);
                                vals.Sort();
                                lock (lk) { lockKm = vals[vals.Count / 2]; lockAt = tn; }
                            }
                        }
                    }
                    lock (lk)
                    {
                        // 미사일은 0.7초, 적기는 1.5초 동안 다시 안 보이면 지움 (한두 장 놓쳐도 깜박이지 않게)
                        UpdateM(tracks, found, now, 30, 2000); // RWR의 MSL은 깜박이므로 2초 동안 붙잡아 둠
                        scanQ.Add(new KeyValuePair<int, List<double[]>>(Environment.TickCount, found));
                        while (scanQ.Count > 60) scanQ.RemoveAt(0);
                        Update(ptracks, planes, now, 15, 1500);
                    }
                    Thread.Sleep(120);
                }
                catch (Exception ex) { Program.Log(ex); Thread.Sleep(1000); }
            }
        }

        static double AngDiff(double a, double b)
        {
            double d = Math.Abs(a - b) % 360;
            return d > 180 ? 360 - d : d;
        }

        public static List<double[]> FindCrop(string file)
        {
            using (Bitmap b = new Bitmap(file))
            {
                int S = b.Width; int[,] l = new int[S, S];
                for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { Color c = b.GetPixel(x, y); l[x, y] = (c.B * 114 + c.G * 587 + c.R * 299) / 1000; }
                List<double> pl; return Find(l, S, out pl);
            }
        }

        List<double[]> Scan(out List<double> planes)
        {
            int S = AreaSize;
            int[,] l = new int[S, S];
            using (Bitmap b = new Bitmap(S, S, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(b)) App.CopyRef(g, AreaX, AreaY, S, S);
                BitmapData bd = b.LockBits(new Rectangle(0, 0, S, S), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                byte[] buf = new byte[bd.Stride * S];
                Marshal.Copy(bd.Scan0, buf, 0, buf.Length);
                b.UnlockBits(bd);
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        int i = y * bd.Stride + x * 3;
                        l[x, y] = (buf[i] * 114 + buf[i + 1] * 587 + buf[i + 2] * 299) / 1000;
                    }
                List<double[]> res = Find(l, S, out planes);
                // 점검용: 미사일을 찾은 RWR 화면을 저장 (0.25초에 한 장, 최대 400장) → 잘못 읽은 것인지 나중에 확인
                if (DebugSave && res.Count > 0 && sw.ElapsedMilliseconds - lastDbgSave >= 250 && dbgSaved < 400)
                {
                    try
                    {
                        lastDbgSave = sw.ElapsedMilliseconds; dbgSaved++;
                        string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "rwr_dbg");
                        Directory.CreateDirectory(dir);
                        StringBuilder nm = new StringBuilder(DateTime.Now.ToString("HHmmss_fff"));
                        foreach (double[] a in res) nm.Append("_").Append((int)Math.Round(a[0])).Append("r").Append((int)Math.Round(a[1] * 100));
                        b.Save(Path.Combine(dir, nm.ToString() + ".png"), ImageFormat.Png);
                    }
                    catch { }
                }
                return res;
            }
        }

        // 글자 획 = 아주 밝고(205 이상) 주변 21x21 평균보다 22 이상 밝은 점
        static List<double[]> Find(int[,] l, int S, out List<double> planes)
        {
            long[,] ii = new long[S + 1, S + 1];
            for (int y = 0; y < S; y++) { long row = 0; for (int x = 0; x < S; x++) { row += l[x, y]; ii[x + 1, y + 1] = ii[x + 1, y] + row; } }
            bool[,] m = new bool[S, S];
            const int R = 10;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    if (l[x, y] < 205) continue;
                    int x0 = Math.Max(0, x - R), y0 = Math.Max(0, y - R), x1 = Math.Min(S, x + R + 1), y1 = Math.Min(S, y + R + 1);
                    long s = ii[x1, y1] - ii[x0, y1] - ii[x1, y0] + ii[x0, y0];
                    if (l[x, y] - (double)s / ((x1 - x0) * (y1 - y0)) >= 22) m[x, y] = true;
                }
            bool[,] md = Dilate(m, S, S);
            int[,] ci = new int[S + 1, S + 1];
            for (int y = 0; y < S; y++) { int row = 0; for (int x = 0; x < S; x++) { row += m[x, y] ? 1 : 0; ci[x + 1, y + 1] = ci[x + 1, y] + row; } }
            List<double[]> raw = new List<double[]>(); // x, y, 점수
            for (int y = 0; y + TH <= S; y++)
                for (int x = 0; x + TW <= S; x++)
                {
                    int cnt = ci[x + TW, y + TH] - ci[x, y + TH] - ci[x + TW, y] + ci[x, y];
                    if (cnt < TN * 0.5 || cnt > TN * 1.8) continue;
                    int hit = 0, bad = 0;
                    for (int b = 0; b < TH; b++)
                        for (int a = 0; a < TW; a++)
                        {
                            if (Tpl[a, b] && md[x + a, y + b]) hit++;
                            if (m[x + a, y + b] && !TplD[a, b]) bad++;
                        }
                    double sc = (hit - bad) / (double)TN;
                    if (sc >= 0.85)
                    {
                        // 가운데 글자가 S인지 확인: S는 맨 위(0~3행)에 가로획이 이어져 19~22열이 차 있고,
                        // V(NVL = 함정 레이더 글자)는 위쪽이 두 갈래로 벌어져 그 자리가 비어 있음
                        int mid = 0;
                        for (int b = 0; b <= 3; b++) for (int a = 19; a <= 22; a++) if (m[x + a, y + b]) mid++;
                        if (mid >= 4) raw.Add(new double[] { x, y, sc, mid }); // 0이면 NVL (저장 화면 131장: NVL 76개 중 75개가 0, MSL 84개는 모두 4 이상)
                    }
                }
            raw.Sort(delegate (double[] p, double[] q) { return q[2].CompareTo(p[2]); });
            List<double[]> keep = new List<double[]>();
            List<double[]> res = new List<double[]>();
            foreach (double[] d in raw)
            {
                bool near = false;
                foreach (double[] k in keep) if (Math.Abs(k[0] - d[0]) < TW && Math.Abs(k[1] - d[1]) < TH) { near = true; break; }
                if (near) continue;
                double cx = d[0] + TW / 2.0 - S / 2.0, cy = d[1] + TH / 2.0 - S / 2.0;
                double rr = Math.Sqrt(cx * cx + cy * cy);
                if (rr > S * 0.43) continue; // RWR 바깥 원 밖은 무시
                // 진짜 MSL은 지금까지 모두 가운데~반지름 0.45 안(저장 그림 수백 장). 바깥쪽에 잡히는 것은 NVL·RFL 글자나 눈 덮인 땅이었음
                if (rr > S * 0.43 * 0.5) continue;
                keep.Add(d);
                double ang = Math.Atan2(cx, -cy) * 180 / Math.PI;
                if (ang < 0) ang += 360;
                res.Add(new double[] { ang, Math.Min(1, rr / (S * 0.43)), d[2], d[0], d[1], d[3] });
            }
            // 한 번에 6개 넘게 잡히면 RWR이 아닌 화면(죽은 뒤 카메라 등)을 읽은 것 → 모두 버림
            if (res.Count > 5) { res.Clear(); keep.Clear(); }
            // 적기 글자: MSL과 겹치는 묶음은 뺌
            planes = new List<double>();
            foreach (Box u in Labels(m, S))
            {
                bool isMsl = false;
                foreach (double[] k in keep)
                    if (u.X0 < k[0] + TW && u.X1 > k[0] && u.Y0 < k[1] + TH && u.Y1 > k[1]) { isMsl = true; break; }
                if (isMsl) continue;
                double cx = (u.X0 + u.X1) / 2.0 - S / 2.0, cy = (u.Y0 + u.Y1) / 2.0 - S / 2.0;
                double ang = Math.Atan2(cx, -cy) * 180 / Math.PI;
                if (ang < 0) ang += 360;
                planes.Add(ang);
            }
            return res;
        }

        // RWR 적기 글자 (J10, E2K 같은 글자 3개 묶음): 낱글자(높이 13~22)가 윗선·높이를 맞춰 나란히 3글자 이상
        class Box { public int X0, Y0, X1, Y1, N; public int W { get { return X1 - X0 + 1; } } public int H { get { return Y1 - Y0 + 1; } } }

        static List<Box> Blobs(bool[,] m, int S)
        {
            int[,] lab = new int[S, S];
            List<Box> res = new List<Box>();
            Stack<int> st = new Stack<int>();
            int id = 0;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    if (!m[x, y] || lab[x, y] != 0) continue;
                    id++;
                    Box b = new Box(); b.X0 = b.X1 = x; b.Y0 = b.Y1 = y;
                    st.Push(y * S + x); lab[x, y] = id;
                    while (st.Count > 0)
                    {
                        int p = st.Pop(), px = p % S, py = p / S;
                        b.N++;
                        if (px < b.X0) b.X0 = px; if (px > b.X1) b.X1 = px; if (py < b.Y0) b.Y0 = py; if (py > b.Y1) b.Y1 = py;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int a = px + dx, c = py + dy;
                                if (a < 0 || c < 0 || a >= S || c >= S || !m[a, c] || lab[a, c] != 0) continue;
                                lab[a, c] = id; st.Push(c * S + a);
                            }
                    }
                    res.Add(b);
                }
            return res;
        }

        static List<Box> Labels(bool[,] m, int S)
        {
            List<Box> gl = new List<Box>();
            foreach (Box b in Blobs(m, S))
            {
                if (b.H < 13 || b.H > 22 || b.W < 3 || b.W > 34) continue;
                double fill = b.N / (double)(b.W * b.H);
                if (fill < 0.22 || fill > 0.75) continue;
                gl.Add(b);
            }
            gl.Sort(delegate (Box a, Box c) { return a.X0.CompareTo(c.X0); });
            List<Box> res = new List<Box>();
            bool[] used = new bool[gl.Count];
            for (int i = 0; i < gl.Count; i++)
            {
                if (used[i]) continue;
                List<int> grp = new List<int>(); grp.Add(i);
                int glyphs = gl[i].W > 17 ? 2 : 1;
                Box last = gl[i];
                for (int j = i + 1; j < gl.Count && grp.Count < 4; j++)
                {
                    Box c = gl[j];
                    int gap = c.X0 - last.X1;
                    if (gap < 0 || gap > 6) continue;
                    if (Math.Abs(c.Y0 - gl[i].Y0) > 3 || Math.Abs(c.Y1 - gl[i].Y1) > 3) continue;
                    grp.Add(j); last = c; glyphs += c.W > 17 ? 2 : 1;
                }
                if (glyphs < 3) continue;
                Box u = new Box(); u.X0 = int.MaxValue; u.Y0 = int.MaxValue; u.X1 = -1; u.Y1 = -1;
                foreach (int k in grp) { used[k] = true; Box c = gl[k]; u.X0 = Math.Min(u.X0, c.X0); u.Y0 = Math.Min(u.Y0, c.Y0); u.X1 = Math.Max(u.X1, c.X1); u.Y1 = Math.Max(u.Y1, c.Y1); }
                double cx = (u.X0 + u.X1) / 2.0 - S / 2.0, cy = (u.Y0 + u.Y1) / 2.0 - S / 2.0;
                double r = Math.Sqrt(cx * cx + cy * cy);
                if (r > S * 0.43 || r < 18) continue;
                res.Add(u);
            }
            return res;
        }

        static bool[,] Dilate(bool[,] m, int w, int h)
        {
            bool[,] o = new bool[w, h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (m[x, y])
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int a = x + dx, c = y + dy;
                                if (a >= 0 && c >= 0 && a < w && c < h) o[a, c] = true;
                            }
            return o;
        }

        // 저장된 화면 파일로 시험할 때 쓰는 입구
        public static List<double[]> FindInFile(string file, int ax, int ay, int size, out List<double> planes)
        {
            using (Bitmap src = new Bitmap(file))
            {
                int[,] l = new int[size, size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        Color c = src.GetPixel(ax + x, ay + y);
                        l[x, y] = (c.B * 114 + c.G * 587 + c.R * 299) / 1000;
                    }
                return Find(l, size, out planes);
            }
        }
    }

    // ---------------- TWS 레이더 화면(B-스코프) 읽기 ----------------
    // 화면 오른쪽 레이더 화면에서 흰 비행기 아이콘을 찾아 (기수 기준 방위°, 거리 km)로 바꿈.
    // 가로 = -70°~+70°, 세로 = 아래 0 km ~ 위 RangeKm. 3인칭 시점, 2560x1440 기준 위치.
    // 게임 오른쪽 위 나침반(기수 방향이 위)의 흰 시야 부채꼴 = 카메라가 보는 방향.
    // 2560x1440 기준 중심 (W-217, 199), 반지름 152. 높이에 비례해 줄임
    static class ConeReader
    {
        public static void Geometry(int W, int H, out float cx, out float cy, out float R)
        {
            float s = H / 1440f; cx = W - 217 * s; cy = 199 * s; R = 152 * s;
        }

        // 부채꼴 방향(위=0, 시계 방향 +, 도). 못 찾으면 NaN. conf = 밝기 차이
        public static double Read(Bitmap b, float cx, float cy, float R, out double conf, out double width)
        {
            conf = 0; width = 0;
            const int NA = 180;
            double[] sc = new double[NA];
            BitmapData bd = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int stride = bd.Stride; byte[] px = new byte[stride * b.Height];
                Marshal.Copy(bd.Scan0, px, 0, px.Length);
                for (int a = 0; a < NA; a++)
                {
                    double th = a * 2 * Math.PI / 180, sn = Math.Sin(th), cs = Math.Cos(th), sum = 0; int cnt = 0;
                    for (double f = 0.12; f <= 0.36; f += 0.02)
                    {
                        int x = (int)Math.Round(cx + R * f * sn), y = (int)Math.Round(cy - R * f * cs);
                        if (x < 0 || y < 0 || x >= b.Width || y >= b.Height) continue;
                        int o = y * stride + x * 4;
                        int bb = px[o], gg = px[o + 1], rr = px[o + 2];
                        sum += Math.Min(rr, Math.Min(gg, bb)); cnt++;
                    }
                    sc[a] = cnt > 0 ? sum / cnt : 0;
                }
            }
            finally { b.UnlockBits(bd); }
            // 가는 선 없애기: 이웃 5개의 가운데 값
            double[] m = new double[NA]; double[] w5 = new double[5];
            for (int a = 0; a < NA; a++) { for (int k = 0; k < 5; k++) w5[k] = sc[(a + k - 2 + NA) % NA]; Array.Sort(w5); m[a] = w5[2]; }
            double[] srt = (double[])m.Clone(); Array.Sort(srt);
            double base0 = srt[NA / 2];
            // 90° 창(부채꼴 폭)을 돌려 가며 바탕보다 밝은 정도의 합이 가장 큰 곳 = 부채꼴
            const int WN = 45;
            int best = 0; double bestSum = double.MinValue;
            for (int c = 0; c < NA; c++)
            {
                double sm = 0;
                for (int k = -WN / 2; k <= WN / 2; k++) sm += m[(c + k + NA) % NA] - base0;
                if (sm > bestSum) { bestSum = sm; best = c; }
            }
            conf = bestSum / WN;
            if (conf < 8) return double.NaN;
            double thr = base0 + Math.Max(6, conf * 0.5);
            int lo = best, hi = best, len = 1;
            while (len < NA && m[(lo - 1 + NA) % NA] > thr) { lo = (lo - 1 + NA) % NA; len++; }
            while (len < NA && m[(hi + 1) % NA] > thr) { hi = (hi + 1) % NA; len++; }
            width = len * 2;
            if (width < 20 || width > 170) return double.NaN;
            double mid = (lo + (len - 1) / 2.0) * 2 * Math.PI / 180;
            double sx = Math.Sin(mid), sy = Math.Cos(mid);
            return Math.Atan2(sx, sy) * 180 / Math.PI;
        }

        public static string TestFile(string fn)
        {
            using (Bitmap b0 = new Bitmap(fn))
            using (Bitmap b = new Bitmap(b0.Width, b0.Height, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(b)) g.DrawImage(b0, 0, 0, b0.Width, b0.Height);
                float cx, cy, R; Geometry(b.Width, b.Height, out cx, out cy, out R);
                double conf, wd; double a = Read(b, cx, cy, R, out conf, out wd);
                return (double.IsNaN(a) ? "없음" : a.ToString("0")) + " conf=" + conf.ToString("0") + " w=" + wd.ToString("0");
            }
        }
    }

    static class RadarScope
    {
        public static bool[,] Mask(int[,] l, int minLum, int minDiff, int R)
        {
            int W = l.GetLength(0), H = l.GetLength(1);
            long[,] ii = new long[W + 1, H + 1];
            for (int y = 0; y < H; y++) { long row = 0; for (int x = 0; x < W; x++) { row += l[x, y]; ii[x + 1, y + 1] = ii[x + 1, y] + row; } }
            bool[,] m = new bool[W, H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (l[x, y] < minLum) continue;
                    int x0 = Math.Max(0, x - R), y0 = Math.Max(0, y - R), x1 = Math.Min(W, x + R + 1), y1 = Math.Min(H, y + R + 1);
                    long sm = ii[x1, y1] - ii[x0, y1] - ii[x1, y0] + ii[x0, y0];
                    if (l[x, y] - (double)sm / ((x1 - x0) * (y1 - y0)) >= minDiff) m[x, y] = true;
                }
            return m;
        }

        // 가로·세로로 len 이상 이어진 밝은 줄(격자선, 훑는 막대)을 지우고, 긴 가로줄(격자) 수를 돌려줌
        static int RemoveLines(bool[,] m, int len, int gridLen)
        {
            int W = m.GetLength(0), H = m.GetLength(1);
            bool[,] kill = new bool[W, H];
            for (int x = 0; x < W; x++)
                for (int y = 0; y < H; )
                {
                    if (!m[x, y]) { y++; continue; }
                    int y0 = y; while (y < H && m[x, y]) y++;
                    if (y - y0 >= len) for (int k = y0; k < y; k++) for (int d = -1; d <= 1; d++) if (x + d >= 0 && x + d < W) kill[x + d, k] = true;
                }
            int grid = 0, lastRow = -10;
            for (int y = 0; y < H; y++)
            {
                bool gridRow = false;
                for (int x = 0; x < W; )
                {
                    if (!m[x, y]) { x++; continue; }
                    int x0 = x; while (x < W && m[x, y]) x++;
                    if (x - x0 >= len) for (int k = x0; k < x; k++) for (int d = -1; d <= 1; d++) if (y + d >= 0 && y + d < H) kill[k, y + d] = true;
                    if (x - x0 >= gridLen) gridRow = true;
                }
                if (gridRow) { if (y - lastRow > 3) grid++; lastRow = y; }
            }
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (kill[x, y]) m[x, y] = false;
            return grid;
        }

        static bool[,] Erode(bool[,] m)
        {
            int W = m.GetLength(0), H = m.GetLength(1);
            bool[,] o = new bool[W, H];
            for (int y = 1; y < H - 1; y++)
                for (int x = 1; x < W - 1; x++)
                {
                    bool all = true;
                    for (int dy = -1; dy <= 1 && all; dy++) for (int dx = -1; dx <= 1; dx++) if (!m[x + dx, y + dy]) { all = false; break; }
                    o[x, y] = all;
                }
            return o;
        }

        // 돌려줌: 표적마다 {방위°(-70~70), 거리 km}. ok = 레이더 화면(격자)이 보였는지
        public static List<double[]> Find(int[,] l, double rangeKm, out bool ok) { return Find(l, rangeKm, 70, out ok); }

        // spanDeg = 레이더 화면 왼쪽·오른쪽 끝 각도 (예: -70°~70° 이면 70, -100°~100° 이면 100)
        public static List<double[]> Find(int[,] l, double rangeKm, double spanDeg, out bool ok)
        {
            int W = l.GetLength(0), H = l.GetLength(1);
            bool[,] m = Mask(l, 200, 30, 8);
            int grid = RemoveLines(m, 24, W / 4);
            List<double[]> res = new List<double[]>();
            ok = grid >= 2;
            if (!ok) return res;
            bool[,] e = Erode(m);
            int[,] lab = new int[W, H];
            Stack<int> st = new Stack<int>();
            List<double[]> pts = new List<double[]>();
            int id = 0;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (!e[x, y] || lab[x, y] != 0) continue;
                    id++;
                    int x0 = x, x1 = x, y0 = y, y1 = y, n = 0; double sx = 0, sy = 0;
                    st.Push(y * W + x); lab[x, y] = id;
                    while (st.Count > 0)
                    {
                        int p = st.Pop(), px = p % W, py = p / W;
                        n++; sx += px; sy += py;
                        if (px < x0) x0 = px; if (px > x1) x1 = px; if (py < y0) y0 = py; if (py > y1) y1 = py;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int a = px + dx, c = py + dy;
                                if (a < 0 || c < 0 || a >= W || c >= H || !e[a, c] || lab[a, c] != 0) continue;
                                lab[a, c] = id; st.Push(c * W + a);
                            }
                    }
                    int bw = x1 - x0 + 1, bh = y1 - y0 + 1;
                    if (n < 6 || bw > 14 || bh > 14 || bw < 4 || bh < 4) continue;
                    double cx = sx / n, cy = sy / n;
                    if (cy < 30 || cx < 22 || cx > W - 8 || cy > H - 6) continue; // 위쪽 글자(-70° 70°), 왼쪽 눈금 띠, 가장자리
                    bool dup = false;
                    foreach (double[] q in pts) if (Math.Abs(q[0] - cx) < 8 && Math.Abs(q[1] - cy) < 8) { dup = true; break; }
                    if (dup) continue;
                    pts.Add(new double[] { cx, cy });
                }
            foreach (double[] q in pts)
                res.Add(new double[] { -spanDeg + q[0] / W * 2 * spanDeg, rangeKm * (1 - q[1] / H) });
            return res;
        }

        // TWS 커서 "|  |": 같은 높이에 나란히 선 짧고 가는 흰 세로 막대 두 개. 찾으면 두 막대 가운데(영역 안 픽셀 좌표)
        public static bool FindCursor(int[,] l, out PointF c)
        {
            c = PointF.Empty;
            int W = l.GetLength(0), H = l.GetLength(1);
            // 줄마다 폭 3~7px 흰 조각을 찾아 세로로 이어 붙임. 격자선(2px)이 막대 속을 지나가도,
            // 표적 아이콘이 옆에 붙어 몇 줄 넓어져도(최대 6줄 끊김 허용) 막대로 잡힘
            List<double[]> tr = new List<double[]>();   // {가운데 x, 시작 y, 마지막 y, 맞은 줄 수}
            for (int y = 30; y < H; y++)
                for (int x = 22; x < W; )
                {
                    if (l[x, y] < 205) { x++; continue; }
                    int x0 = x; while (x < W && l[x, y] >= 205) x++;
                    int w = x - x0;
                    if (w < 3 || w > 7) continue;
                    double cx = (x0 + x - 1) / 2.0;
                    double[] hit = null;
                    foreach (double[] t in tr) if (Math.Abs(t[0] - cx) <= 1.5 && y - t[2] <= 7 && y > t[2]) { hit = t; break; }
                    if (hit != null) { hit[0] = (hit[0] * hit[3] + cx) / (hit[3] + 1); hit[2] = y; hit[3]++; }
                    else tr.Add(new double[] { cx, y, y, 1 });
                }
            List<double[]> bars2 = new List<double[]>();
            foreach (double[] t in tr)
            {
                double span = t[2] - t[1] + 1;
                if (!(span >= 17 && span <= 30 && t[3] >= 13 && t[3] / span >= 0.6)) continue;
                // 막대 위·아래 끝 바로 밖은 비어 있어야 함 (격자선 2px는 괜찮음). 표적 아이콘의 속도 줄은 끝에 아이콘 머리가 붙어 있어 걸러짐
                int bx = (int)Math.Round(t[0]); bool clean = true;
                for (int k = 2; k <= 4 && clean; k++)
                    foreach (int yy in new int[] { (int)t[1] - k, (int)t[2] + k })
                    {
                        if (yy < 0 || yy >= H) continue;
                        int run = 0;
                        for (int xx = Math.Max(0, bx - 4); xx <= Math.Min(W - 1, bx + 4); xx++) { if (l[xx, yy] >= 205) { run++; if (run >= 3) { clean = false; break; } } else run = 0; }
                        if (!clean) break;
                    }
                if (clean) bars2.Add(t);
            }
            double best2 = double.MaxValue;
            for (int i = 0; i < bars2.Count; i++)
                for (int j = 0; j < bars2.Count; j++)
                {
                    double[] a = bars2[i], b = bars2[j];
                    double dx = b[0] - a[0];
                    if (dx < 14 || dx > 70) continue;
                    double dt = Math.Abs(a[1] - b[1]), db = Math.Abs(a[2] - b[2]);
                    if (dt > 3 || db > 3) continue;
                    double cost = dt + db + dx * 0.01;
                    if (cost < best2) { best2 = cost; c = new PointF((float)((a[0] + b[0]) / 2), (float)((Math.Min(a[1], b[1]) + Math.Max(a[2], b[2])) / 2)); }
                }
            if (best2 < double.MaxValue) return true;
            bool[,] m = Mask(l, 185, 30, 8);
            // (예전 방법) 세로로 12~34px 이어진 밝은 줄
            List<int[]> runs = new List<int[]>();
            for (int x = 0; x < W; x++)
                for (int y = 0; y < H; )
                {
                    if (!m[x, y]) { y++; continue; }
                    int y0 = y; while (y < H && m[x, y]) y++;
                    int len = y - y0;
                    if (len >= 12 && len <= 60 && y0 >= 30) runs.Add(new int[] { x, y0, y - 1 });
                }
            // 옆 칸끼리 묶어 막대로: {왼쪽 x, 오른쪽 x, 위, 아래}
            List<int[]> bars = new List<int[]>();
            foreach (int[] r in runs)
            {
                int[] hit = null;
                foreach (int[] b in bars)
                    if (r[0] - b[1] <= 1 && r[0] >= b[1] && Math.Abs(r[1] - b[2]) <= 3 && Math.Abs(r[2] - b[3]) <= 3) { hit = b; break; }
                if (hit != null) { hit[1] = r[0]; hit[2] = Math.Min(hit[2], r[1]); hit[3] = Math.Max(hit[3], r[2]); }
                else bars.Add(new int[] { r[0], r[0], r[1], r[2] });
            }
            // 가는 막대만 (폭 5px 이하, 양옆 2px 바깥은 대부분 어두움)
            List<int[]> thin = new List<int[]>();
            foreach (int[] b in bars)
            {
                if (b[1] - b[0] + 1 > 6 || b[0] < 22) continue;
                int side = 0, len = b[3] - b[2] + 1;
                for (int y = b[2]; y <= b[3]; y++)
                {
                    if (b[0] - 2 >= 0 && m[b[0] - 2, y]) side++;
                    if (b[1] + 2 < W && m[b[1] + 2, y]) side++;
                }
                if (side <= len / 2) thin.Add(b);
            }
            // 같은 높이·같은 길이의 두 막대, 10~80px 떨어짐
            double best = double.MaxValue;
            for (int i = 0; i < thin.Count; i++)
                for (int j = 0; j < thin.Count; j++)
                {
                    int[] a = thin[i], b = thin[j];
                    int dx = b[0] - a[1];
                    if (dx < 8 || dx > 70) continue;
                    int dt = Math.Abs(a[2] - b[2]), db = Math.Abs(a[3] - b[3]);
                    if (dt > 3 || db > 3) continue;
                    double cost = dt + db;
                    if (cost < best)
                    {
                        best = cost;
                        c = new PointF((a[0] + b[1]) / 2f, (Math.Min(a[2], b[2]) + Math.Max(a[3], b[3])) / 2f);
                    }
                }
            return best < double.MaxValue;
        }

        // 락온·지정 표적의 흰 동그라미 (반지름 약 15px, 선 3~4px). 찾으면 가운데
        public static bool FindCircle(int[,] l, out PointF c)
        {
            c = PointF.Empty;
            int W = l.GetLength(0), H = l.GetLength(1);
            const int N = 32;
            double[] cs = new double[N], sn = new double[N];
            for (int i = 0; i < N; i++) { cs[i] = Math.Cos(i * 2 * Math.PI / N); sn[i] = Math.Sin(i * 2 * Math.PI / N); }
            int bestScore = 0;
            for (int y = 50; y < H - 20; y++)
                for (int x = 40; x < W - 20; x++)
                {
                    // 빠른 거르기: 오른쪽·왼쪽 13~17px 안에 밝은 점이 있어야 함
                    bool rr = false, ll = false;
                    for (int r = 13; r <= 17 && !(rr && ll); r++) { if (x + r < W && l[x + r, y] >= 205) rr = true; if (x - r >= 0 && l[x - r, y] >= 205) ll = true; }
                    if (!rr || !ll) continue;
                    for (int r = 13; r <= 17; r++)
                    {
                        int on = 0, inner = 0, outer = 0;
                        for (int i = 0; i < N; i++)
                        {
                            int px = (int)Math.Round(x + cs[i] * r), py = (int)Math.Round(y + sn[i] * r);
                            if (px < 0 || py < 0 || px >= W || py >= H) continue;
                            if (l[px, py] >= 205) on++;
                            int ix = (int)Math.Round(x + cs[i] * (r - 6)), iy = (int)Math.Round(y + sn[i] * (r - 6));
                            if (ix >= 0 && iy >= 0 && ix < W && iy < H && l[ix, iy] >= 205) inner++;
                            int ox = (int)Math.Round(x + cs[i] * (r + 6)), oy = (int)Math.Round(y + sn[i] * (r + 6));
                            if (ox >= 0 && oy >= 0 && ox < W && oy < H && l[ox, oy] >= 205) outer++;
                        }
                        if (on >= 27 && inner <= 5 && outer <= 8)
                        {
                            int score = on * 4 - inner - outer;
                            if (score > bestScore) { bestScore = score; c = new PointF(x, y); }
                        }
                    }
                }
            return bestScore > 0;
        }

        public static bool FindCircleInFile(string file, out PointF c)
        {
            using (Bitmap src = new Bitmap(file))
            {
                int w = src.Width, h = src.Height; int[,] l = new int[w, h];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { Color cc = src.GetPixel(x, y); l[x, y] = (cc.B * 114 + cc.G * 587 + cc.R * 299) / 1000; }
                return FindCircle(l, out c);
            }
        }

        public static bool FindCursorInFile(string file, out PointF c)
        {
            using (Bitmap src = new Bitmap(file))
            {
                int w = src.Width, h = src.Height; int[,] l = new int[w, h];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { Color cc = src.GetPixel(x, y); l[x, y] = (cc.B * 114 + cc.G * 587 + cc.R * 299) / 1000; }
                return FindCursor(l, out c);
            }
        }

        public static int[,] Grab(int ax, int ay, int w, int h)
        {
            int[,] l = new int[w, h];
            using (Bitmap b = new Bitmap(w, h, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(b)) App.CopyRef(g, ax, ay, w, h);
                BitmapData bd = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                byte[] buf = new byte[bd.Stride * h];
                Marshal.Copy(bd.Scan0, buf, 0, buf.Length);
                b.UnlockBits(bd);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * bd.Stride + x * 3;
                        l[x, y] = (buf[i] * 114 + buf[i + 1] * 587 + buf[i + 2] * 299) / 1000;
                    }
            }
            return l;
        }

        public static List<double[]> FindInFile(string file, int ax, int ay, int w, int h, double rangeKm, out bool ok)
        {
            using (Bitmap src = new Bitmap(file))
            {
                int[,] l = new int[w, h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        Color c = src.GetPixel(ax + x, ay + y);
                        l[x, y] = (c.B * 114 + c.G * 587 + c.R * 299) / 1000;
                    }
                return Find(l, rangeKm, out ok);
            }
        }
    }

    // 레이더로 한 번 잡은 표적: 지도 위 위치(m)로 기억해서 내가 돌아도 방향·거리를 계속 계산
    // ---------------- TWS 락온 거리 읽기 ----------------
    // 락온하면 표적 위치에 검은 "[ ]" 상자가 뜨고 오른쪽 위에 "54.3 km"가 나옴. 그 상자를 찾아 숫자를 읽음.
    // 숫자 모양은 2026-12-11 저장 화면 37장에서 뽑음 (맞힘 27/28, 못 읽는 장면은 건너뜀)
    static class LockReader
    {
        static readonly string[] Tpl = {
            "0" + "aachjjjeaaaejjeehjjccjheaacejdejeaaaaahihhaaaaaacjjhaaaaaacjhhaaaaaacjihaaaaaacjhhaaaaaacjhhaaaaaacjjhaaaaaacjhhaacaaacjhhcaaaaacjejhaaaachhahhhcccejdacehiijgea",
            "1" + "aaacijeedcaaeijjgeddegjjiieedcggeccgeedaccaacgceddaaaacgdedcaaaacgeedcaaaacgdedcaaaacgceddaaaacgcedcaaaacgcedcaaaacgceddaaaacgdeddaaaacgcedcaaaacgeeddiiiiiiijjj",
            "2" + "aacgijhdaaadijggijgaciidbbbgjdijdaaaabjjjjaaabaaijcdaaaaaaihabaaaabgjbaaaaabhjeaabaadihdaaaaagigbaaaabijdbaaaabhjbaaaaaafjdaabaaaajjbaaaaaaajjbbbbbbbbjjiiiiiiii",
            "3" + "ihhiiihhibhhhhhhiiibabbbbbfjeaaaaaabjdbaaaaabidbbaaaadiebbaaaachjhgcbaaadhiiiihbaaaabbbhiebbaaaaaaijcbaaaaaadjhecbaaaaeiheccaaabeifibbaaaahfbhhcbbdhibaceghhhgdb",
            "4" + "aaaaaachebaaaaacgjebaaaaafjjebaaaabfjjebaaaagfeiebaaabicbhebaaaheaciebabhhaabhebafhbaachebfjdaaachfbjjgeeeeijfjjjjjjjjjjbabcbcfjfeaaaaaabgebaaaaaaciebaaaaaabheb",
            "5" + "chhhhiihgbejjiiiihhcejeaaaaaaaejeaaaaaaaejeaaaaaaaejfcddcbaaejjjjjjidachfbbbbhicaaaaaaaaheaaaaaaaaejcbaaaaaaejjeaaaaaaejjeaaaaaaejfhcaaaaahecjhbaabfjcacfhiihgda",
            "6" + "aabffggfcaabfgeddfgcagfgedegefcifddcddefhieaaaaaceiiebceecadhjiiiiiigaijifdddgifhifdaaadhijieaaaaacijieaaaaaajhieaaaaaaihieaaaaaaifjhbaaaahhajjhedegjeaaehjjjgeb",
            "7" + "iiiiiijjiiiiiiiiiiiibbbbbbbbgjaaaaaaabgjaaaaaaadjeabbbbbagibaaaaaaejeaaaaaaciibaaaaaafjbaaaaaaejfaaaaaabgibaaaaaadjeaaaaaaafjaaaaaaabgiaaaaaaabjfaaaaabadibaaaaa",
            "8" + "aaefjjgeaaagjfffjjgagjfaaaadjdjeaaaaaagjjdaaaaaagjjiaaaaaaggdjfaaaagjbaahjghihbaaafjffjgaaagffaadjgagidaaaabjgidaaaaaabjjdaaaaaagjjgaaaaaagjgjfaaaagggaefiiihggb",
            "9" + "aadejjidaaaejigfjjjadjgdaaafjegidaaaaaggjgaaaaaabhjgaaaaaabhjiaaaaaadihjeaaaabiiajjjddejjiaafjjjgfiiaaabccbabiaaaaaaaabiieaaaaaabhfjdaaaaaiebjgeaaagjdacfhiiifea",
        };
        const int GW = 10, GH = 16, Dark = 60, TextDark = 70;

        // 상자 {왼, 위, 오른, 아래}
        public static List<int[]> Boxes(int[,] l, int W, int H)
        {
            List<int[]> res = new List<int[]>();
            for (int y = 2; y < H - 90; y++)
                for (int x = 2; x < W - 90; x++)
                {
                    if (l[x, y] > Dark) continue;
                    bool ok = true;
                    for (int k = 0; k < 18 && ok; k++) if (l[x + k, y + 1] > Dark || l[x + 1, y + k] > Dark) ok = false;
                    if (!ok) continue;
                    if (l[x - 2, y + 8] <= Dark + 30 || l[x + 8, y - 2] <= Dark + 30) continue;
                    int xr = -1;
                    for (int w = 60; w <= 80; w++)
                    {
                        int x2 = x + w;
                        if (x2 + 2 >= W) break;
                        bool c = true;
                        for (int k = 0; k < 18 && c; k++) if (l[x2 - k, y + 1] > Dark || l[x2 - 1, y + k] > Dark) c = false;
                        if (c && l[x2 + 2, y + 8] > Dark + 30) { xr = x2; break; }
                    }
                    if (xr < 0) continue;
                    int w0 = xr - x, yb = -1;
                    for (int h = w0 - 8; h <= w0 + 8; h++)
                    {
                        int y2 = y + h; if (y2 + 2 >= H) break;
                        bool c = true;
                        for (int k = 0; k < 18 && c; k++) if (l[x + k, y2 - 1] > Dark || l[x + 1, y2 - k] > Dark) c = false;
                        if (c && l[x + 8, y2 + 2] > Dark + 30) { yb = y2; break; }
                    }
                    if (yb < 0) continue;
                    bool dup = false;
                    foreach (int[] q in res) if (Math.Abs(q[0] - x) < 10 && Math.Abs(q[1] - y) < 10) dup = true;
                    if (!dup) res.Add(new int[] { x, y, xr, yb });
                    if (res.Count > 6) return res;
                }
            return res;
        }

        static List<int[]> Glyphs(int[,] l, int x0, int y0, int w, int h)
        {
            bool[] col = new bool[w];
            for (int x = 0; x < w; x++) { int n = 0; for (int y = 0; y < h; y++) if (l[x0 + x, y0 + y] < TextDark) n++; col[x] = n >= 2; }
            List<int[]> res = new List<int[]>();
            for (int x = 0; x < w; )
            {
                if (!col[x]) { x++; continue; }
                int a = x; while (x < w && col[x]) x++;
                int b = x - 1, ya = 999, yb = -1, n = 0;
                for (int xx = a; xx <= b; xx++) for (int y = 0; y < h; y++) if (l[x0 + xx, y0 + y] < TextDark) { n++; if (y < ya) ya = y; if (y > yb) yb = y; }
                if (n < 6) continue;
                res.Add(new int[] { a, b, ya, yb, n });
            }
            return res;
        }

        static double[] Norm(int[,] l, int x0, int y0, int[] g)
        {
            double[] v = new double[GW * GH];
            int gw = g[1] - g[0] + 1, gh = g[3] - g[2] + 1;
            for (int j = 0; j < GH; j++)
                for (int i = 0; i < GW; i++)
                {
                    int xa = g[0] + i * gw / GW, xb = g[0] + Math.Max((i + 1) * gw / GW, i * gw / GW + 1);
                    int ya = g[2] + j * gh / GH, yb = g[2] + Math.Max((j + 1) * gh / GH, j * gh / GH + 1);
                    int n = 0, t = 0;
                    for (int y = ya; y < yb; y++) for (int x = xa; x < xb; x++) { t++; if (l[x0 + x, y0 + y] < TextDark) n++; }
                    v[j * GW + i] = t > 0 ? n / (double)t : 0;
                }
            return v;
        }

        static double ReadKm(int[,] l, int W, int H, int[] bx)
        {
            int x0 = bx[2] + 4, y0 = bx[1] - 4, w = 170, h = 30;
            if (x0 + w > W || y0 < 0 || y0 + h > H) return double.NaN;
            List<int[]> gl = Glyphs(l, x0, y0, w, h);
            StringBuilder sb = new StringBuilder();
            int lastEnd = -1;
            foreach (int[] g in gl)
            {
                if (lastEnd >= 0 && g[0] - lastEnd > 14) break;
                if (lastEnd < 0 && g[0] > 12) return double.NaN;
                int gw = g[1] - g[0] + 1, gh = g[3] - g[2] + 1;
                if (gh <= 7 && gw <= 7 && g[3] >= 22) { sb.Append('.'); lastEnd = g[1]; continue; }
                if (gh < 16 || gh > 21 || gw < 5 || gw > 13) return double.NaN;
                double[] v = Norm(l, x0, y0, g);
                int best = -1; double bd = double.MaxValue, second = double.MaxValue;
                for (int k = 0; k < Tpl.Length; k++)
                {
                    double d = 0; string t = Tpl[k];
                    for (int i = 0; i < v.Length; i++) { double e = v[i] - (t[1 + i] - 'a') / 9.0; d += e * e; }
                    if (d < bd) { second = bd; bd = d; best = k; } else if (d < second) second = d;
                }
                if (bd > 30 || second - bd < 2) return double.NaN; // 애매하면 안 읽음 (5와 6 등)
                sb.Append(Tpl[best][0]);
                lastEnd = g[1];
            }
            string txt = sb.ToString();
            if (!Regex.IsMatch(txt, @"^\d{1,3}(\.\d)?$")) return double.NaN;
            return double.Parse(txt, CultureInfo.InvariantCulture);
        }

        // 화면(밝기 배열)에서 락온 거리 찾기. 상자 가운데 위치도 돌려줌
        public static double Find(int[,] l, int W, int H, out Point center)
        {
            center = Point.Empty;
            foreach (int[] bx in Boxes(l, W, H))
            {
                double km = ReadKm(l, W, H, bx);
                if (!double.IsNaN(km)) { center = new Point((bx[0] + bx[2]) / 2, (bx[1] + bx[3]) / 2); return km; }
            }
            return double.NaN;
        }

        public static int[,] Fill(int[,] buf, int W, int H)
        {
            if (buf == null || buf.GetLength(0) != W || buf.GetLength(1) != H) buf = new int[W, H];
            using (Bitmap b = new Bitmap(W, H, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(0, 0, 0, 0, new Size(W, H));
                BitmapData bd = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                byte[] px = new byte[bd.Stride * H];
                Marshal.Copy(bd.Scan0, px, 0, px.Length);
                b.UnlockBits(bd);
                for (int y = 0; y < H; y++)
                {
                    int r = y * bd.Stride;
                    for (int x = 0; x < W; x++) { int i = r + x * 3; buf[x, y] = (px[i] * 114 + px[i + 1] * 587 + px[i + 2] * 299) / 1000; }
                }
            }
            return buf;
        }

        public static double FindInFile(string file)
        {
            using (Bitmap src = new Bitmap(file))
            {
                int W = src.Width, H = src.Height;
                int[,] l = new int[W, H];
                BitmapData bd = src.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                byte[] px = new byte[bd.Stride * H];
                Marshal.Copy(bd.Scan0, px, 0, px.Length);
                src.UnlockBits(bd);
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int i = y * bd.Stride + x * 3; l[x, y] = (px[i] * 114 + px[i + 1] * 587 + px[i + 2] * 299) / 1000; }
                Point c;
                return Find(l, W, H, out c);
            }
        }
    }

    class RadarTrack    {
        public double X, Y, Vx, Vy, FixX, FixY;
        public long Last, FixT;
        public int Hits;
        public double RawAz, RawKm, DispBrg, DispKm;   // 마지막으로 레이더 화면에서 읽은 값 / 화면에 그리는 값
        public bool DispInit;
    }

    class Telemetry    {
        readonly object lk = new object();
        HudData cur = new HudData();
        public HudData Get() { lock (lk) return cur; }
        void Set(HudData d) { lock (lk) cur = d; }

        // 기체별 애프터버너 연료 소모량 (kg/초) - 애프터버너를 켜고 날 때 실제로 재서 기억
        readonly Dictionary<string, double> abRates = new Dictionary<string, double>();
        bool abDirty;
        public void LoadAbRates(Dictionary<string, double> src)
        {
            lock (lk) foreach (KeyValuePair<string, double> kv in src) abRates[kv.Key] = kv.Value;
        }
        public bool TakeAbRates(Dictionary<string, double> dst)
        {
            lock (lk)
            {
                if (!abDirty) return false;
                foreach (KeyValuePair<string, double> kv in abRates) dst[kv.Key] = kv.Value;
                abDirty = false;
                return true;
            }
        }

        class Wc : WebClient
        {
            protected override WebRequest GetWebRequest(Uri a)
            {
                WebRequest r = base.GetWebRequest(a);
                r.Timeout = 700;
                HttpWebRequest h = r as HttpWebRequest;
                if (h != null) h.ReadWriteTimeout = 700;
                return r;
            }
        }

        static readonly Regex Num = new Regex("\"([^\"]+)\"\\s*:\\s*(-?\\d+(?:\\.\\d+)?(?:[eE][-+]?\\d+)?)", RegexOptions.Compiled);
        static readonly Regex PlayerRx = new Regex("\\{[^{}]*\"icon\"\\s*:\\s*\"Player\"[^{}]*\\}", RegexOptions.Compiled);
        static readonly Regex ValidRx = new Regex("\"valid\"\\s*:\\s*true", RegexOptions.Compiled);
        static readonly Regex ArmyRx = new Regex("\"army\"\\s*:\\s*\"(\\w+)\"", RegexOptions.Compiled);
        static readonly Regex ObjRx = new Regex("\\{[^{}]*\\}", RegexOptions.Compiled);
        static readonly Regex ColRx = new Regex("\"color\\[\\]\"\\s*:\\s*\\[\\s*(\\d+)\\s*,\\s*(\\d+)\\s*,\\s*(\\d+)\\s*\\]", RegexOptions.Compiled);
        static readonly Regex MinRx = new Regex("\"map_min\"\\s*:\\s*\\[\\s*(-?[\\d.]+)\\s*,\\s*(-?[\\d.]+)\\s*\\]", RegexOptions.Compiled);
        static readonly Regex MaxRx = new Regex("\"map_max\"\\s*:\\s*\\[\\s*(-?[\\d.]+)\\s*,\\s*(-?[\\d.]+)\\s*\\]", RegexOptions.Compiled);
        static readonly Regex TypeRx = new Regex("\"type\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.Compiled);
        const string Base = "http://127.0.0.1:8111/";

        public void Start()
        {
            Thread t = new Thread(Loop);
            t.IsBackground = true;
            t.Start();
        }

        // 게임 창 제목에 " - 상태"가 붙어 있고 대기 중이 아니면 비행 중 (게임 창을 못 찾으면 막지 않음)
        public static string Army = "", EnemyDbg = "";
        static readonly Regex IconRx = new Regex("\"icon\"\\s*:\\s*\"([^\"]*)\"", RegexOptions.Compiled);
        // WTRTI 비행 모델 목록(비행기·헬기만 들어 있음)에 있는 기체인지. army 값이 없을 때만 씀. 목록이 없으면 막지 않음
        static HashSet<string> aircraftIds;
        static bool IsAircraft(string id)
        {
            if (aircraftIds == null)
            {
                aircraftIds = new HashSet<string>();
                try
                {
                    string fm = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads\\WTRTI_한글판\\FM\\fm_names_db.csv");
                    foreach (string ln in File.ReadAllLines(fm)) { int k = ln.IndexOf(";"); if (k > 0) aircraftIds.Add(ln.Substring(0, k)); }
                }
                catch { }
            }
            if (string.IsNullOrEmpty(id)) return false;
            return aircraftIds.Count == 0 || aircraftIds.Contains(id);
        }

        static bool GameTitleFlying()
        {
            try
            {
                Process[] ps = Process.GetProcessesByName("aces");
                if (ps.Length == 0) return true;
                string t = ps[0].MainWindowTitle;
                foreach (Process p in ps) p.Dispose();
                if (string.IsNullOrEmpty(t)) return true;
                return t.Contains(" - ") && !t.Contains("대기 중");
            }
            catch { return true; }
        }

        static Dictionary<string, double> Parse(string s)
        {
            Dictionary<string, double> m = new Dictionary<string, double>();
            foreach (Match x in Num.Matches(s))
            {
                double v;
                if (double.TryParse(x.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                    m[x.Groups[1].Value] = v;
            }
            return m;
        }

        static double V(Dictionary<string, double> m, string k)
        {
            double v;
            return m.TryGetValue(k, out v) ? v : double.NaN;
        }

        void Loop()
        {
            Wc wc = new Wc();
            wc.Proxy = null;
            wc.Encoding = Encoding.UTF8;
            Stopwatch sw = Stopwatch.StartNew();
            long lastMap = -100000, lastInd = -100000, lastPlayer = -100000, lastTitle = -100000;
            bool titleFlying = false;
            double hdg = double.NaN, mapW = double.NaN, mapH = double.NaN, posX = double.NaN, posY = double.NaN;
            long lastMapInfo = -100000;
            List<KeyValuePair<double, double>> enemies = new List<KeyValuePair<double, double>>();
            double homeKm = double.NaN, homeBrg = double.NaN;
            List<double[]> homes = new List<double[]>(), foeBases = new List<double[]>();
            bool air = false;
            string vtype = "";
            double abOnSince = -1, lastAbUpdate = -100;
            List<KeyValuePair<double, double>> fuelHist = new List<KeyValuePair<double, double>>();
        double fuelRateS = double.NaN, tasS = double.NaN, lastFuelT = 0;   // 부드럽게 한 연료 소모량(kg/s)·진대기속도
            List<KeyValuePair<double, double>> abHist = new List<KeyValuePair<double, double>>();
            Dictionary<string, double> indRaw = new Dictionary<string, double>();
            double prevT = -1, prevV = double.NaN, prevE = double.NaN, accS = double.NaN, sepS = double.NaN;
            while (true)
            {
                try
                {
                    string s = wc.DownloadString(Base + "state");
                    long now = sw.ElapsedMilliseconds;
                    bool valid = ValidRx.IsMatch(s);
                    if (now - lastInd > 200)
                    {
                        lastInd = now;
                        string ind = wc.DownloadString(Base + "indicators");
                        indRaw = Parse(ind);
                        Match am = ArmyRx.Match(ind);
                        Match tm = TypeRx.Match(ind);
                        string nt = tm.Success ? tm.Groups[1].Value : "";
                        // 비행기를 탈 때만 (지상전 탱크 = 숨김, 지상전에서 비행기로 나가면 = 보임)
                        Army = am.Success ? am.Groups[1].Value : "";
                        air = ValidRx.IsMatch(ind) && (Army == "air" || (Army.Length == 0 && IsAircraft(nt)));
                        if (nt != vtype) { vtype = nt; fuelHist.Clear(); abHist.Clear(); }
                    }
                    if (valid && air && now - lastMap > 60)
                    {
                        lastMap = now;
                        hdg = double.NaN;
                        try
                        {
                            // 새 판이 시작되면(내 기체가 3초 넘게 안 보이다가 나타남) 지도 크기를 바로 다시 읽음 (이전 판 크기로 계산하지 않게)
                            if (now - lastMapInfo > 5000 || double.IsNaN(mapW) || now - lastPlayer > 3000)
                            {
                                lastMapInfo = now;
                                string mi = wc.DownloadString(Base + "map_info.json");
                                Match a = MinRx.Match(mi), b = MaxRx.Match(mi);
                                if (!(a.Success && b.Success)) { mapW = double.NaN; mapH = double.NaN; }
                                if (a.Success && b.Success)
                                {
                                    mapW = double.Parse(b.Groups[1].Value, CultureInfo.InvariantCulture) - double.Parse(a.Groups[1].Value, CultureInfo.InvariantCulture);
                                    mapH = double.Parse(b.Groups[2].Value, CultureInfo.InvariantCulture) - double.Parse(a.Groups[2].Value, CultureInfo.InvariantCulture);
                                }
                            }
                            string mo = wc.DownloadString(Base + "map_obj.json");
                            Match pm = PlayerRx.Match(mo);
                            posX = double.NaN; posY = double.NaN;
                            enemies = new List<KeyValuePair<double, double>>();
                            List<double[]> allies = new List<double[]>();
                            StringBuilder edbg = new StringBuilder();
                            int oldOnly = 0;
                            if (pm.Success)
                            {
                                lastPlayer = now;
                                Dictionary<string, double> pd = Parse(pm.Value);
                                double dx = V(pd, "dx"), dy = V(pd, "dy");
                                if (!double.IsNaN(dx) && !double.IsNaN(dy) && (dx != 0 || dy != 0))
                                {
                                    double h = Math.Atan2(dx, -dy) * 180 / Math.PI;
                                    if (h < 0) h += 360;
                                    hdg = h;
                                }
                                // 적기 방향·거리 (지도 좌표는 0~1, 아래쪽이 +y)
                                double px = V(pd, "x"), py = V(pd, "y");
                                if (!double.IsNaN(px) && !double.IsNaN(py) && !double.IsNaN(mapW)) { posX = px * mapW; posY = py * mapH; }
                                if (!double.IsNaN(hdg) && !double.IsNaN(px) && !double.IsNaN(mapW) && mapW > 0)
                                    foreach (Match om in ObjRx.Matches(mo))
                                    {
                                        string ov = om.Value;
                                        if (ov.IndexOf("\"aircraft\"") < 0 || ov.IndexOf("\"Player\"") >= 0) continue;
                                        Match cm = ColRx.Match(ov);
                                        if (!cm.Success) continue;
                                        int cr = int.Parse(cm.Groups[1].Value), cg = int.Parse(cm.Groups[2].Value), cb = int.Parse(cm.Groups[3].Value);
                                        // 진짜 빨강만 적 (예전 기준은 노랑·주황 = 내 기체·분대 표시도 적으로 잡을 수 있었음)
                                        // 아군 기체(파랑·분대 초록) 위치는 따로 모아 둠 (미베에 아군이 더 가까운지 보는 데 씀)
                                        if ((cb >= 180 && cr <= 100) || (cg >= 180 && cr <= 150 && cb <= 150))
                                        {
                                            Dictionary<string, double> fd = Parse(ov);
                                            double fx = V(fd, "x"), fy = V(fd, "y");
                                            if (!double.IsNaN(fx) && !double.IsNaN(fy)) allies.Add(new double[] { fx, fy });
                                            continue;
                                        }
                                        if (!(cr >= 180 && cg <= 100 && cb <= 100)) { if (cr >= cb + 60) oldOnly++; continue; }
                                        Dictionary<string, double> od = Parse(ov);
                                        double ex = V(od, "x"), ey = V(od, "y");
                                        if (double.IsNaN(ex) || double.IsNaN(ey)) continue;
                                        double mx = (ex - px) * mapW, my = (ey - py) * mapH;
                                        double dist = Math.Sqrt(mx * mx + my * my) / 1000.0;
                                        double brg = Math.Atan2(mx, -my) * 180 / Math.PI - hdg;
                                        while (brg < 0) brg += 360;
                                        while (brg >= 360) brg -= 360;
                                        enemies.Add(new KeyValuePair<double, double>(brg, dist));
                                        if (edbg.Length < 160)
                                        {
                                            Match ic = IconRx.Match(ov);
                                            edbg.Append(ic.Success ? ic.Groups[1].Value : "?").Append(':').Append(dist.ToString("0.0", CultureInfo.InvariantCulture)).Append("km@").Append((int)brg).Append(',');
                                        }
                                    }
                                enemies.Sort(delegate (KeyValuePair<double, double> p1, KeyValuePair<double, double> p2) { return p1.Value.CompareTo(p2.Value); });
                                // 가장 가까운 아군(파란) 비행장: 활주로 양 끝(sx,sy / ex,ey)의 가운데
                                homeKm = double.NaN; homeBrg = double.NaN; homes.Clear(); foeBases.Clear();
                                if (!double.IsNaN(hdg) && !double.IsNaN(px) && !double.IsNaN(mapW) && mapW > 0)
                                    foreach (Match om in ObjRx.Matches(mo))
                                    {
                                        string ov = om.Value;
                                        // 폭격 지점(적 미니베이스) = 빨간 bombing_point {x, y}. 부수면 지도에서 사라짐
                                        bool bomb = ov.IndexOf("\"bombing_point\"") >= 0;
                                        if (!bomb && ov.IndexOf("\"airfield\"") < 0) continue;
                                        Match cm = ColRx.Match(ov);
                                        if (!cm.Success) continue;
                                        int ar = int.Parse(cm.Groups[1].Value), ag = int.Parse(cm.Groups[2].Value), ab = int.Parse(cm.Groups[3].Value);
                                        bool friendly = ab >= 180 && ar <= 100, foe = ar >= 180 && ag <= 100 && ab <= 100;
                                        if (!friendly && !foe) continue;
                                        if (bomb && !foe) continue;   // 미니베이스는 적 것만
                                        Dictionary<string, double> od = Parse(ov);
                                        double ax = bomb ? V(od, "x") : (V(od, "sx") + V(od, "ex")) / 2, ay = bomb ? V(od, "y") : (V(od, "sy") + V(od, "ey")) / 2;
                                        if (double.IsNaN(ax) || double.IsNaN(ay)) continue;
                                        // 활주로 길이 800m 미만 = 미니베이스 (표시만 하고 귀환 계산에는 안 씀, 설정에서 켜고 끔)
                                        double rlx = (V(od, "ex") - V(od, "sx")) * mapW, rly = (V(od, "ey") - V(od, "sy")) * mapH;
                                        bool mini = bomb || Math.Sqrt(rlx * rlx + rly * rly) < 800;
                                        double mx = (ax - px) * mapW, my = (ay - py) * mapH;
                                        double dist = Math.Sqrt(mx * mx + my * my) / 1000.0;
                                        double brg = Math.Atan2(mx, -my) * 180 / Math.PI - hdg;
                                        while (brg < 0) brg += 360;
                                        while (brg >= 360) brg -= 360;
                                        if (foe)
                                        {
                                            // 15 km 안의 미베: 아군 기체가 나보다 그 미베에 더 가까우면 "아군이 먼저 감" 표시 (4번째 값 = 1)
                                            double taken = 0;
                                            if (mini && dist <= 15)
                                                foreach (double[] al in allies)
                                                {
                                                    double qx = (ax - al[0]) * mapW, qy = (ay - al[1]) * mapH;
                                                    if (Math.Sqrt(qx * qx + qy * qy) / 1000.0 < dist) { taken = 1; break; }
                                                }
                                            foeBases.Add(mini ? new double[] { dist, brg, 1, taken } : new double[] { dist, brg });
                                            continue;
                                        }
                                        if (mini) continue;   // 아군 미니베이스는 표시 안 함 (사용자 요청: 적 것만)
                                        homes.Add(new double[] { dist, brg });
                                        if (!double.IsNaN(homeKm) && dist >= homeKm) continue;
                                        homeKm = dist; homeBrg = brg;
                                    }
                                EnemyDbg = "map=" + (double.IsNaN(mapW) ? "?" : (mapW / 1000).ToString("0", CultureInfo.InvariantCulture)) + "km E[" + edbg + "]" + (oldOnly > 0 ? " skipYellow=" + oldOnly : "");
                            }
                        }
                        catch { hdg = double.NaN; posX = double.NaN; enemies = new List<KeyValuePair<double, double>>(); }
                    }

                    Dictionary<string, double> m = Parse(s);
                    HudData d = new HudData();
                    d.Connected = true;
                    // 격납고·전투 대기 중에도 state는 값이 나오므로, 지도에 내 기체가 있을 때(실제로 날고 있을 때)만 표시
                    // 시험 비행 뒤 격납고에서도 지도에 내 기체가 남아 있을 때가 있어서 게임 창 제목도 봄
                    // (격납고 = "워 썬더 (DirectX 12, 64bit)", 비행 중 = "... - 시험 비행" / "... - 전투 중", 대기열 = "... - 대기 중")
                    if (now - lastTitle > 1000) { lastTitle = now; titleFlying = GameTitleFlying(); }
                    d.InMission = now - lastPlayer < 3000 && titleFlying;
                    // 격추된 뒤(관전 화면): 게임은 부서진 내 기체 값을 계속 보냄 → 연료 0 · 엔진 회전 0 · 거의 멈춤이면 숨김
                    // (16:15 관전 중 측정: Mfuel 0, RPM 0, IAS 3~5. 출격 대기 중인 기체는 연료가 있어서 해당 없음)
                    double rpm1 = V(m, "RPM 1"), fuel1 = V(m, "Mfuel, kg"), ias1 = V(m, "IAS, km/h");
                    d.Dead = !double.IsNaN(fuel1) && fuel1 <= 0 && !(rpm1 > 0) && !(ias1 >= 50);
                    d.Valid = valid && air && m.ContainsKey("IAS, km/h") && d.InMission && !d.Dead;
                    d.Ias = V(m, "IAS, km/h"); d.Tas = V(m, "TAS, km/h"); d.Alt = V(m, "H, m");
                    d.Mach = V(m, "M"); d.Aoa = V(m, "AoA, deg"); d.G = V(m, "Ny"); d.Vy = V(m, "Vy, m/s");
                    d.Fuel = V(m, "Mfuel, kg"); d.Thr = V(m, "throttle 1, %"); d.Hdg = hdg; d.Enemies = enemies; d.HomeKm = homeKm; d.HomeBrg = homeBrg; d.Homes = new List<double[]>(homes); d.FoeBases = new List<double[]>(foeBases); d.PosX = posX; d.PosY = posY; d.VType = vtype;
                    d.Raw = m; d.RawInd = indRaw;
                    // 가속도(진대기속도 변화)와 비잉여 출력(SEP = 에너지 높이 변화)을 0.5초마다 계산, 부드럽게
                    {
                        double tt = now / 1000.0, vms = d.Tas / 3.6;
                        double en = 9.81 * d.Alt + vms * vms / 2;
                        if (prevT < 0 || double.IsNaN(prevV) || double.IsNaN(vms)) { prevT = tt; prevV = vms; prevE = en; }
                        else if (tt - prevT >= 0.5)
                        {
                            double a = (vms - prevV) / (tt - prevT), sp = (en - prevE) / (tt - prevT) / 9.81;
                            accS = double.IsNaN(accS) || Math.Abs(a - accS) > 30 ? a : accS * 0.5 + a * 0.5;
                            sepS = double.IsNaN(sepS) || Math.Abs(sp - sepS) > 300 ? sp : sepS * 0.5 + sp * 0.5;
                            prevT = tt; prevV = vms; prevE = en;
                        }
                        d.Accel = accS; d.Sep = sepS;
                    }

                    // 연료 계산
                    //  - 현재 상태로: 최근 10초 동안 실제로 줄어든 연료량 기준
                    //  - 애프터버너로: 스로틀 100% 초과(애프터버너/WEP)일 때 잰 소모량 기준, 기체별로 기억
                    double t = now / 1000.0;
                    if (!d.Valid || double.IsNaN(d.Fuel)) { fuelHist.Clear(); abHist.Clear(); abOnSince = -1; fuelRateS = double.NaN; tasS = double.NaN; }
                    else
                    {
                        if (fuelHist.Count > 0 && d.Fuel > fuelHist[fuelHist.Count - 1].Value + 1) { fuelHist.Clear(); abHist.Clear(); abOnSince = -1; fuelRateS = double.NaN; tasS = double.NaN; }
                        fuelHist.Add(new KeyValuePair<double, double>(t, d.Fuel));
                        while (fuelHist.Count > 0 && t - fuelHist[0].Key > 10) fuelHist.RemoveAt(0);
                        double span = t - fuelHist[0].Key, used = fuelHist[0].Value - d.Fuel;
                        // 스로틀을 잠깐 바꿀 때마다 값이 크게 튀지 않게: 최근 10초 소모량을 12초에 걸쳐 천천히 따라감
                        double dtF = Math.Max(0, Math.Min(2, t - lastFuelT)); lastFuelT = t;
                        if (span >= 4 && used > 0.05)
                        {
                            double r = used / span;
                            if (double.IsNaN(fuelRateS)) fuelRateS = r; else fuelRateS += (r - fuelRateS) * (1 - Math.Exp(-dtF / 12.0));
                        }
                        if (!double.IsNaN(d.Tas)) { if (double.IsNaN(tasS)) tasS = d.Tas; else tasS += (d.Tas - tasS) * (1 - Math.Exp(-dtF / 5.0)); }
                        if (!double.IsNaN(fuelRateS) && fuelRateS > 0)
                        {
                            d.FuelTime = d.Fuel / fuelRateS;
                            if (!double.IsNaN(tasS)) d.RangeKm = d.FuelTime * tasS / 3600.0;
                        }

                        bool ab = !double.IsNaN(d.Thr) && d.Thr > 100.5;
                        if (!ab) { abHist.Clear(); abOnSince = -1; }
                        else
                        {
                            if (abOnSince < 0) abOnSince = t;
                            // 켜고 처음 2초(엔진이 올라가는 동안)는 빼고 잼
                            if (t - abOnSince >= 2) abHist.Add(new KeyValuePair<double, double>(t, d.Fuel));
                            while (abHist.Count > 0 && t - abHist[0].Key > 15) abHist.RemoveAt(0);
                            if (abHist.Count > 0 && t - lastAbUpdate >= 1)
                            {
                                double aspan = t - abHist[0].Key, aused = abHist[0].Value - d.Fuel;
                                if (aspan >= 4 && aused > 0.5)
                                {
                                    lastAbUpdate = t;
                                    double r = aused / aspan, prev;
                                    lock (lk)
                                    {
                                        // 연료가 새는 중이면 값이 커지므로: 작아지는 쪽은 빨리, 커지는 쪽은 천천히 따라감
                                        if (!abRates.TryGetValue(vtype, out prev) || prev <= 0) prev = r;
                                        abRates[vtype] = r < prev ? prev * 0.5 + r * 0.5 : prev * 0.9 + r * 0.1;
                                        abDirty = true;
                                    }
                                }
                            }
                        }
                        double rate;
                        lock (lk) { if (!abRates.TryGetValue(vtype, out rate)) rate = 0; }
                        if (rate > 0) d.AbTime = d.Fuel / rate;
                    }
                    Set(d);
                    Thread.Sleep(50);
                }
                catch
                {
                    Set(new HudData());
                    fuelHist.Clear();
                    air = false;
                    lastInd = -100000;
                    Thread.Sleep(1000);
                }
            }
        }
    }

    // ---------------- 그리기 도구 ----------------
    class Painter : IDisposable
    {
        public static FontFamily Fam = MakeFam("Malgun Gothic");
        public static float TextMul = 1f; // 글자 크기 배율
        static int fontStyle = (int)FontStyle.Bold;
        static FontFamily MakeFam(string name)
        {
            try { return new FontFamily(name); }
            catch { try { return new FontFamily("Malgun Gothic"); } catch { return FontFamily.GenericSansSerif; } }
        }
        public static void SetFont(string name)
        {
            if (Fam != null && Fam.Name == name) return;
            Fam = MakeFam(name);
            fontStyle = Fam.IsStyleAvailable(FontStyle.Bold) ? (int)FontStyle.Bold : Fam.IsStyleAvailable(FontStyle.Regular) ? (int)FontStyle.Regular : (int)FontStyle.Italic;
        }

        readonly Graphics g;
        readonly Pen line, outline;
        readonly SolidBrush fill;

        // 어두운 색이면 테두리·배경을 흰색 계열로 (검은 글자에 검은 테두리면 안 보이므로)
        public static bool IsDark(Color c) { return c.R * 0.299 + c.G * 0.587 + c.B * 0.114 < 110; }
        public static Color Halo(Color c, int alpha)
        {
            return IsDark(c) ? Color.FromArgb(alpha, 255, 255, 255) : Color.FromArgb(alpha, 0, 0, 0);
        }

        readonly Color halo;
        public static float OutlineMul = 1f; // 테두리 굵기 배율 (0 = 테두리 없음)

        public Painter(Graphics g, Color c)
        {
            this.g = g;
            // 반투명 색이면 검은 테두리도 같은 만큼 투명하게 (안 그러면 테두리만 진하게 남음)
            halo = Halo(c, 240 * c.A / 255);
            line = new Pen(c, 2.4f);
            outline = new Pen(Halo(c, OutlineMul > 0 ? 225 * c.A / 255 : 0), 2.4f + 3.2f * OutlineMul);
            foreach (Pen p in new Pen[] { line, outline })
            {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            }
            fill = new SolidBrush(c);
        }

        public void Dispose() { line.Dispose(); outline.Dispose(); fill.Dispose(); }

        // 선 굵기 바꾸기 (테두리는 같은 만큼 같이). 기본 2.4
        public float Thick(float w) { float old = line.Width, extra = outline.Width - line.Width; line.Width = w; outline.Width = w + extra; return old; }
        public void Line(float x1, float y1, float x2, float y2)
        {
            g.DrawLine(outline, x1, y1, x2, y2);
            g.DrawLine(line, x1, y1, x2, y2);
        }

        // 항공 폭탄 (꼬리 날개 위, 머리 아래). (x, y) = 가운데쯤
        public void Bomb(float x, float y) { Bomb(x, y, 90); }
        public void Bomb(float x, float y, int fillA)
        {
            using (GraphicsPath gp = new GraphicsPath())
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(line.Color.A * fillA / 255, line.Color)))
            {
                gp.AddBezier(x, y + 9, x - 4.6f, y + 7, x - 4.6f, y - 1, x - 3.5f, y - 4);
                gp.AddLine(x - 3.5f, y - 4, x + 3.5f, y - 4);
                gp.AddBezier(x + 3.5f, y - 4, x + 4.6f, y - 1, x + 4.6f, y + 7, x, y + 9);
                gp.CloseFigure();
                gp.StartFigure();
                gp.AddLines(new PointF[] { new PointF(x - 3.5f, y - 4), new PointF(x - 5.5f, y - 8.5f), new PointF(x + 5.5f, y - 8.5f), new PointF(x + 3.5f, y - 4) });
                gp.StartFigure();
                gp.AddLine(x, y - 4, x, y - 8.5f);
                g.DrawPath(outline, gp);
                g.FillPath(sb, gp);
                g.DrawPath(line, gp);
            }
        }
        // 적 기지 = 비스듬한 활주로 (네모 + 가운데 점선). k = 크기 배율
        public void Runway(float x, float y, float k)
        {
            using (GraphicsPath gp = new GraphicsPath())
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(line.Color.A * 80 / 255, line.Color)))
            using (Matrix m = new Matrix())
            {
                float w = 9 * k, h = 4.5f * k;
                gp.AddRectangle(new RectangleF(x - w, y - h, w * 2, h * 2));
                for (int i = -1; i <= 1; i++) { gp.StartFigure(); gp.AddLine(x + i * 3 * k - 1.2f * k, y, x + i * 3 * k + 1.2f * k, y); }
                m.RotateAt(-25, new PointF(x, y));
                gp.Transform(m);
                g.DrawPath(outline, gp);
                g.FillPath(sb, gp);
                g.DrawPath(line, gp);
            }
        }
        public void Poly(bool close, params PointF[] p)
        {
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddLines(p);
                if (close) gp.CloseFigure();
                g.DrawPath(outline, gp);
                g.DrawPath(line, gp);
            }
        }

        public void Circle(float cx, float cy, float r)
        {
            g.DrawEllipse(outline, cx - r, cy - r, 2 * r, 2 * r);
            g.DrawEllipse(line, cx - r, cy - r, 2 * r, 2 * r);
        }

        public void Text(string t, float size, float x, float y, StringAlignment al)
        {
            size *= TextMul;
            // 작은 화면(App.ResK < 1)에서 글자가 너무 작아져 한글이 뭉개지지 않게:
            // 2560x1440 에서의 픽셀 크기(최대 12px)보다는 작아지지 않게 함. 1440p 이상에서는 그대로
            if (App.ResK < 1f)
            {
                float sc;
                using (Matrix mx = g.Transform) sc = Math.Abs(mx.Elements[0]);
                if (sc > 0)
                {
                    float px = size * sc, floor = Math.Min(12f, px / App.ResK);
                    if (px < floor) size = floor / sc;
                }
            }
            RectangleF r;
            if (al == StringAlignment.Near) r = new RectangleF(x, y - size, 1000, size * 2);
            else if (al == StringAlignment.Far) r = new RectangleF(x - 1000, y - size, 1000, size * 2);
            else r = new RectangleF(x - 500, y - size, 1000, size * 2);
            using (GraphicsPath gp = new GraphicsPath())
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = al;
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                gp.AddString(t, Fam, fontStyle, size, r, sf);
                if (OutlineMul > 0)
                    using (Pen op = new Pen(halo, Math.Max(3.2f, size * 0.3f) * OutlineMul))
                    {
                        op.LineJoin = LineJoin.Round;
                        g.DrawPath(op, gp);
                    }
                g.FillPath(fill, gp);
            }
        }

        public static string F(double v, string fmt)
        {
            return double.IsNaN(v) ? "---" : v.ToString(fmt, CultureInfo.InvariantCulture);
        }
    }

    // ---------------- HUD 항목 (각각 따로 움직이는 투명 창) ----------------
    abstract class HudItem : Form
    {
        public readonly string Key, Title;
        public ItemCfg Cfg;
        protected readonly App app;
        bool editing;
        protected bool Editing { get { return editing; } }

        protected abstract SizeF BaseSize { get; }
        protected abstract void Draw(Painter p, Graphics g, HudData d);

        // 줄마다 켜고 끌 수 있는 항목이면 {아이디, 이름} 목록, 아니면 null
        public virtual string[,] RowDefs { get { return null; } }
        public virtual bool UseBackdrop { get { return true; } }
        public virtual bool IsGauge { get { return false; } }   // 게이지면 우클릭 메뉴에 가로/세로
        public bool RowOn(string id) { return !Cfg.HiddenRows.Contains(id); }
        public virtual bool HasContent
        {
            get
            {
                string[,] r = RowDefs;
                if (r == null) return true;
                for (int i = 0; i < r.GetLength(0); i++) if (RowOn(r[i, 0])) return true;
                return false;
            }
        }

        protected HudItem(App a, string key, string title)
        {
            app = a; Key = key; Title = title;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Text = "WT HUD - " + title;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= N.WS_EX_LAYERED | N.WS_EX_TOOLWINDOW | N.WS_EX_NOACTIVATE | N.WS_EX_TOPMOST | N.WS_EX_TRANSPARENT;
                return cp;
            }
        }

        public void SetEditing(bool e)
        {
            editing = e;
            int ex = N.GetWindowLong(Handle, N.GWL_EXSTYLE);
            if (e) ex &= ~N.WS_EX_TRANSPARENT; else ex |= N.WS_EX_TRANSPARENT;
            N.SetWindowLong(Handle, N.GWL_EXSTYLE, ex);
        }

        public void KeepTop()
        {
            N.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0002 | 0x0001 | 0x0010);
        }

        // 크기가 바뀔 때 가운데를 그대로 두는 항목 (적기 링)
        public virtual bool KeepCenter { get { return false; } }
        bool rendered;

        public Size ExpectedSize()
        {
            float s = app.Cfg.Scale * Cfg.Scale * App.ResK;
            return new Size((int)Math.Ceiling(BaseSize.Width * s) + 16, (int)Math.Ceiling(BaseSize.Height * s) + 16);
        }

        readonly object renderLock = new object();
        IntPtr hwnd;
        public void Render(HudData d) { hwnd = Handle; lock (renderLock) RenderCore(d); }

        // 링 전용 스레드에서 부름: 크기·위치는 그대로 두고 그림만 다시 (크기가 바뀌어야 하면 false → 다음 보통 그리기 때)
        public bool RenderQuick(HudData d)
        {
            lock (renderLock)
            {
                if (!rendered || editing || dib == IntPtr.Zero || hwnd == IntPtr.Zero) return false;
                float s = app.Cfg.Scale * Cfg.Scale * App.ResK;
                const int pad = 8;
                int w = (int)Math.Ceiling(BaseSize.Width * s) + pad * 2;
                int h = (int)Math.Ceiling(BaseSize.Height * s) + pad * 2;
                if (w != dibW || h != dibH) return false;
                using (Graphics g = Graphics.FromImage(dibBmp))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.TranslateTransform(pad, pad);
                    g.ScaleTransform(s, s);
                    using (Painter p = new Painter(g, app.ColorOf(this))) Draw(p, g, d);
                    g.Flush(FlushIntention.Sync);
                }
                PushDib();
                return true;
            }
        }

        void RenderCore(HudData d)
        {
            float s = app.Cfg.Scale * Cfg.Scale * App.ResK;
            const int pad = 8;
            int w = (int)Math.Ceiling(BaseSize.Width * s) + pad * 2;
            int h = (int)Math.Ceiling(BaseSize.Height * s) + pad * 2;
            if (KeepCenter && rendered && (Width != w || Height != h))
            {
                Location = new Point(Left - (w - Width) / 2, Top - (h - Height) / 2);
                Cfg.X = Left; Cfg.Y = Top;
            }
            rendered = true;
            Bitmap bmp = Canvas(w, h);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                if (!editing && app.Cfg.Backdrop > 0 && UseBackdrop)
                    using (SolidBrush b = new SolidBrush(app.Cfg.BackColor.HasValue ? Color.FromArgb(app.Cfg.Backdrop, app.Cfg.BackColor.Value) : Painter.Halo(app.ColorOf(this), app.Cfg.Backdrop)))
                    using (GraphicsPath rr = RoundRect(new RectangleF(1, 1, w - 2, h - 2), 8))
                        g.FillPath(b, rr);
                if (editing)
                {
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillRectangle(b, 0, 0, w, h);
                    using (Pen pn = new Pen(Color.FromArgb(230, 255, 255, 255), 1.5f))
                    {
                        pn.DashStyle = DashStyle.Dash;
                        g.DrawRectangle(pn, 1, 1, w - 3, h - 3);
                    }
                    if (FreeResize)   // 모서리·변 손잡이
                        using (SolidBrush hb = new SolidBrush(Color.White))
                        {
                            int[] xs = { 0, w / 2 - 4, w - 9 }, ys = { 0, h / 2 - 4, h - 9 };
                            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) if (i != 1 || j != 1) g.FillRectangle(hb, xs[i], ys[j], 9, 9);
                        }
                }
                GraphicsState st = g.Save();
                g.TranslateTransform(pad, pad);
                g.ScaleTransform(s, s);
                using (Painter p = new Painter(g, app.ColorOf(this))) Draw(p, g, d);
                g.Restore(st);
                if (editing)
                    using (Painter p = new Painter(g, Color.White)) p.Text(Title, 13, 6, 11, StringAlignment.Near);
                if (Width != w || Height != h) Size = new Size(w, h);
                g.Flush(FlushIntention.Sync);
                PushDib();
            }
        }

        static GraphicsPath RoundRect(RectangleF r, float rad)
        {
            GraphicsPath gp = new GraphicsPath();
            float d = rad * 2;
            gp.AddArc(r.X, r.Y, d, d, 180, 90);
            gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            gp.CloseFigure();
            return gp;
        }

        IntPtr dib = IntPtr.Zero, dibBits = IntPtr.Zero;
        int dibW, dibH;
        Bitmap dibBmp;
        Bitmap Canvas(int w, int h)
        {
            if (dib != IntPtr.Zero && w == dibW && h == dibH) return dibBmp;
            if (dibBmp != null) { dibBmp.Dispose(); dibBmp = null; }
            if (dib != IntPtr.Zero) { N.DeleteObject(dib); dib = IntPtr.Zero; }
            N.BITMAPINFOHEADER bi = new N.BITMAPINFOHEADER();
            bi.biSize = 40; bi.biWidth = w; bi.biHeight = -h; bi.biPlanes = 1; bi.biBitCount = 32;
            dib = N.CreateDIBSection(IntPtr.Zero, ref bi, 0, out dibBits, IntPtr.Zero, 0);
            dibW = w; dibH = h;
            dibBmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, dibBits);
            return dibBmp;
        }
        void PushDib()
        {
            IntPtr scr = N.GetDC(IntPtr.Zero), mem = N.CreateCompatibleDC(scr), old = IntPtr.Zero;
            try
            {
                old = N.SelectObject(mem, dib);
                N.SIZE sz = new N.SIZE(); sz.cx = dibW; sz.cy = dibH;
                N.POINT src = new N.POINT();
                N.BLENDFUNCTION bf = new N.BLENDFUNCTION();
                bf.BlendOp = 0; bf.BlendFlags = 0; bf.SourceConstantAlpha = WinAlpha; bf.AlphaFormat = 1;
                N.UpdateLayeredWindow(hwnd, scr, IntPtr.Zero, ref sz, mem, ref src, 0, ref bf, 2);
            }
            finally
            {
                if (old != IntPtr.Zero) N.SelectObject(mem, old);
                N.DeleteDC(mem);
                N.ReleaseDC(IntPtr.Zero, scr);
            }
        }

        void Push(Bitmap bmp)
        {
            IntPtr scr = N.GetDC(IntPtr.Zero), mem = N.CreateCompatibleDC(scr), hb = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                hb = bmp.GetHbitmap(Color.FromArgb(0));
                old = N.SelectObject(mem, hb);
                N.SIZE sz = new N.SIZE(); sz.cx = bmp.Width; sz.cy = bmp.Height;
                N.POINT src = new N.POINT();
                N.BLENDFUNCTION bf = new N.BLENDFUNCTION();
                bf.BlendOp = 0; bf.BlendFlags = 0; bf.SourceConstantAlpha = WinAlpha; bf.AlphaFormat = 1;
                N.UpdateLayeredWindow(Handle, scr, IntPtr.Zero, ref sz, mem, ref src, 0, ref bf, 2);
            }
            finally
            {
                if (old != IntPtr.Zero) N.SelectObject(mem, old);
                if (hb != IntPtr.Zero) N.DeleteObject(hb);
                N.DeleteDC(mem);
                N.ReleaseDC(IntPtr.Zero, scr);
            }
        }
        // HUD 전체 투명도 (설정 > 모양 > 투명도). 편집 모드에서는 100%
        byte WinAlpha { get { return editing ? (byte)255 : (byte)Math.Round(Math.Max(20, Math.Min(100, app.Cfg.Opacity)) * 2.55); } }

        // 편집 모드에서 끌 때 격자에 붙이기 (Shift 누르면 자유롭게). 왼쪽·위 또는 오른쪽·아래 중 가까운 쪽 변을 붙임, 링은 가운데를 붙임
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0216 && SnapOn)
            {
                int[] r = new int[4];
                Marshal.Copy(m.LParam, r, 0, 4);
                Point np = SnapPos(r[0], r[1], r[2] - r[0], r[3] - r[1]);
                r[2] = np.X + (r[2] - r[0]); r[3] = np.Y + (r[3] - r[1]); r[0] = np.X; r[1] = np.Y;
                Marshal.Copy(r, 0, m.LParam, 4);
                m.Result = new IntPtr(1);
                return;
            }
            base.WndProc(ref m);
        }
        bool SnapOn { get { return editing && app.Cfg.GridSnap && (Control.ModifierKeys & Keys.Shift) == 0; } }
        // 보이는 점선 테두리(창 가장자리)를 격자 선에 맞춤. 링은 가운데
        Point SnapPos(int x, int y, int w, int h)
        {
            if (KeepCenter) return new Point(app.SnapX(x + w / 2) - w / 2, app.SnapY(y + h / 2) - h / 2);
            int nx = app.SnapX(x), rx = app.SnapX(x + w) - w;
            if (Math.Abs(rx - x) < Math.Abs(nx - x)) nx = rx;
            int ny = app.SnapY(y), ry = app.SnapY(y + h) - h;
            if (Math.Abs(ry - y) < Math.Abs(ny - y)) ny = ry;
            return new Point(nx, ny);
        }

        // 편집 모드에서 이 점을 누르면 크기 조절인지 (적기 링의 원 테두리)
        protected virtual bool ResizeHit(Point p) { return false; }
        protected virtual void ResizeTo(Point screen) { }
        bool resizing;

        // 모서리·변 잡고 크기 바꾸기 (모서리 = 전체 크기, 변 = 눈금이면 길이만, 아니면 전체 크기)
        protected virtual bool FreeResize { get { return true; } }
        public virtual bool StretchX { get { return false; } }
        public virtual bool StretchY { get { return false; } }
        protected float SX { get { return StretchX ? Cfg.SX : 1f; } }
        protected float SY { get { return StretchY ? Cfg.SY : 1f; } }
        int grip;   // 1 왼 2 오른 4 위 8 아래
        Point gStart; float gScale, gSX, gSY; Rectangle gRect;

        int GripAt(Point p)
        {
            if (!FreeResize) return 0;
            const int E = 14;
            int g = 0;
            if (p.X < E) g |= 1; else if (p.X >= Width - E) g |= 2;
            if (p.Y < E) g |= 4; else if (p.Y >= Height - E) g |= 8;
            return g;
        }

        static Cursor GripCursor(int g)
        {
            bool hx = (g & 3) != 0, hy = (g & 12) != 0;
            if (hx && hy) return (g == 5 || g == 10) ? Cursors.SizeNWSE : Cursors.SizeNESW;
            return hx ? Cursors.SizeWE : Cursors.SizeNS;
        }

        static float Lim(float v, float lo, float hi) { return Math.Max(lo, Math.Min(hi, v)); }

        void GripTo(Point scr)
        {
            float dx = scr.X - gStart.X, dy = scr.Y - gStart.Y;
            if (app.Cfg.GridSnap && (Control.ModifierKeys & Keys.Shift) == 0)
            {
                if ((grip & 2) != 0) dx = app.SnapX(gRect.Right + (int)dx) - gRect.Right;
                if ((grip & 1) != 0) dx = app.SnapX(gRect.Left + (int)dx) - gRect.Left;
                if ((grip & 8) != 0) dy = app.SnapY(gRect.Bottom + (int)dy) - gRect.Bottom;
                if ((grip & 4) != 0) dy = app.SnapY(gRect.Top + (int)dy) - gRect.Top;
            }
            if ((grip & 1) != 0) dx = -dx;
            if ((grip & 4) != 0) dy = -dy;
            float cw = Math.Max(20, gRect.Width - 16), ch = Math.Max(20, gRect.Height - 16);
            float rx = (cw + dx) / cw, ry = (ch + dy) / ch;
            bool hx = (grip & 3) != 0, hy = (grip & 12) != 0;
            if (hx && hy) Cfg.Scale = Lim(gScale * (rx + ry) / 2, 0.4f, 4f);
            else if (hx) { if (StretchX) Cfg.SX = Lim(gSX * rx, 0.5f, 4f); else Cfg.Scale = Lim(gScale * rx, 0.4f, 4f); }
            else { if (StretchY) Cfg.SY = Lim(gSY * ry, 0.5f, 4f); else Cfg.Scale = Lim(gScale * ry, 0.4f, 4f); }
            Render(app.Current);
            int x = (grip & 1) != 0 ? gRect.Right - Width : gRect.Left;
            int y = (grip & 4) != 0 ? gRect.Bottom - Height : gRect.Top;
            if (Left != x || Top != y) Location = new Point(x, y);
            Cfg.X = Left; Cfg.Y = Top;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!editing) return;
            if (resizing) { ResizeTo(Cursor.Position); return; }
            if (grip != 0) { GripTo(Cursor.Position); return; }
            int g = GripAt(e.Location);
            Cursor = ResizeHit(e.Location) ? Cursors.SizeNWSE : g != 0 ? GripCursor(g) : Cursors.SizeAll;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (resizing) { resizing = false; Capture = false; app.Save(); app.Restack(); }
            if (grip != 0) { grip = 0; Capture = false; app.Save(); app.Restack(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!editing) return;
            if (e.Button == MouseButtons.Left && ResizeHit(e.Location)) { resizing = true; Capture = true; return; }
            if (e.Button == MouseButtons.Left && GripAt(e.Location) != 0)
            {
                grip = GripAt(e.Location); gStart = Cursor.Position;
                gScale = Cfg.Scale; gSX = Cfg.SX; gSY = Cfg.SY; gRect = Bounds;
                Capture = true;
                return;
            }
            if (e.Button == MouseButtons.Left)
            {
                N.ReleaseCapture();
                N.SendMessage(Handle, 0xA1, new IntPtr(2), IntPtr.Zero); // 창 끌기
                if (SnapOn) { Point sp = SnapPos(Left, Top, Width, Height); if (sp != Location) Location = sp; }   // 놓을 때 한 번 더 격자에 맞춤
                Cfg.X = Left; Cfg.Y = Top;
                app.Save();
                app.Restack();
            }
            else if (e.Button == MouseButtons.Right) app.ShowItemMenu(this);
        }
    }

    // 게임 RWR 화면을 그대로 복사해서 원하는 자리에 띄움 (편집 모드에서 끌어서 옮기기, 오른쪽 클릭으로 크기)
    class RwrCopyItem : HudItem
    {
        public RwrCopyItem(App a) : base(a, "rwrcopy", "RWR 화면 (게임 RWR 복사)") { }
        protected override SizeF BaseSize { get { return new SizeF(400, 400); } }
        public override bool UseBackdrop { get { return false; } }
        public override bool HasContent { get { return Editing || app.Previewing || app.Rwr.MirrorFresh; } }

        protected override void Draw(Painter p, Graphics g, HudData d)
        {
            if (app.Rwr.DrawRaw(g, new RectangleF(0, 0, 400, 400))) return;
            // 편집·미리보기: 자리 표시
            using (Pen pn = new Pen(Color.FromArgb(200, 255, 255, 255), 2f)) g.DrawEllipse(pn, 10, 10, 380, 380);
            using (Pen pn = new Pen(Color.FromArgb(120, 255, 255, 255), 1.5f)) g.DrawEllipse(pn, 100, 100, 200, 200);
            using (Painter q = new Painter(g, Color.White))
            {
                q.Text("RWR", 30, 200, 185, StringAlignment.Center);
                q.Text("게임 RWR이 여기에 그대로 나옴", 15, 200, 225, StringAlignment.Center);
            }
        }
    }
    // 과속 경고: 기체 한계 속도를 넘으면 조준점 아래에 지금 속도를 크게 빨간 글자로
    // 블랙아웃 게이지: 조준점 아래 가로 막대 (초록 → 노랑 40% → 빨강 깜빡 75%)
    class GBarItem : HudItem
    {
        public GBarItem(App a) : base(a, "gbar", "블랙아웃 게이지 (조준점 아래)") { }
        protected override SizeF BaseSize { get { return Cfg.Vertical ? new SizeF(90, 300 * SY) : new SizeF(300 * SX, 50); } }
        // 막대 방향으로 늘리면 길이만 늘어남 (다른 변·모서리 = 전체 크기)
        public override bool StretchX { get { return !Cfg.Vertical; } }
        public override bool StretchY { get { return Cfg.Vertical; } }
        public override bool UseBackdrop { get { return false; } }
        public override bool HasContent { get { return true; } }
        public override bool IsGauge { get { return true; } }

        protected override void Draw(Painter p, Graphics g, HudData d)
        {
            double v = App.GLoad;
            Color baseC = app.ColorOf(this);
            Color c = v >= 75 ? (App.BlinkOn ? Color.FromArgb(255, 50, 50) : Color.FromArgb(255, 160, 160))
                    : v >= 40 ? Color.FromArgb(255, 201, 60) : baseC;
            string gt = "G " + (double.IsNaN(d.G) ? "--" : d.G.ToString("0.0", CultureInfo.InvariantCulture)), pt = ((int)Math.Round(v)) + "%";
            if (Cfg.Vertical)
            {
                // 세로: 아래에서 위로 차오름, 글자는 막대 밑
                float H = 300 * SY;
                RectangleF vb = new RectangleF(36, 8, 18, H - 64);
                using (Pen h = new Pen(Painter.Halo(baseC, 160), 4f)) g.DrawRectangle(h, vb.X, vb.Y, vb.Width, vb.Height);
                if (v > 0)
                {
                    float fh = (float)((vb.Height - 4) * Math.Min(100, v) / 100.0);
                    using (SolidBrush b = new SolidBrush(c)) g.FillRectangle(b, vb.X + 2, vb.Bottom - 2 - fh, vb.Width - 4, fh);
                }
                using (Pen pn = new Pen(baseC, 1.6f)) g.DrawRectangle(pn, vb.X, vb.Y, vb.Width, vb.Height);
                using (Pen t = new Pen(Color.FromArgb(150, baseC), 1f))
                    foreach (double m in new double[] { 40, 75 }) { float y = vb.Bottom - (float)(vb.Height * m / 100.0); g.DrawLine(t, vb.X - 4, y, vb.X, y); }
                using (Painter q = new Painter(g, c))
                {
                    q.Text(gt, 15, 45, H - 38, StringAlignment.Center);
                    q.Text(pt, 15, 45, H - 14, StringAlignment.Center);
                }
                return;
            }
            using (Painter q = new Painter(g, c))
            {
                q.Text(gt, 15, 8, 12, StringAlignment.Near);
                q.Text(pt, 15, 300 * SX - 8, 12, StringAlignment.Far);
            }
            RectangleF box = new RectangleF(8, 28, 300 * SX - 16, 14);
            using (Pen h = new Pen(Painter.Halo(baseC, 160), 4f)) g.DrawRectangle(h, box.X, box.Y, box.Width, box.Height);
            if (v > 0)
                using (SolidBrush b = new SolidBrush(c)) g.FillRectangle(b, box.X + 2, box.Y + 2, (float)((box.Width - 4) * v / 100.0), box.Height - 4);
            using (Pen pn = new Pen(baseC, 1.6f)) g.DrawRectangle(pn, box.X, box.Y, box.Width, box.Height);
            // 40%·75% 눈금
            using (Pen t = new Pen(Color.FromArgb(150, baseC), 1f))
                foreach (double m in new double[] { 40, 75 }) { float x = box.X + (float)(box.Width * m / 100.0); g.DrawLine(t, x, box.Y - 3, x, box.Y); }
        }
    }

    class OverspeedItem : HudItem
    {
        public OverspeedItem(App a) : base(a, "ovs", "과속 속도 (조준점 아래)") { }
        protected override SizeF BaseSize { get { return new SizeF(440, 132); } }
        public override bool UseBackdrop { get { return false; } }
        public override bool HasContent { get { return app.OverspeedShow; } }

        protected override void Draw(Painter p, Graphics g, HudData d)
        {
            double v = d.Ias;
            string t = double.IsNaN(v) ? "--- km/h" : ((int)Math.Round(v)) + " km/h";
            // 부서지기 100 km/h 전부터: 빨강 ↔ 흰색으로 아주 빠르게 깜빡 + 빨간 테두리
            bool crit = app.OverspeedCrit;
            bool on = !crit || App.FastBlink;
            Color tc = on ? Color.FromArgb(255, 255, 40, 40) : Color.White;
            if (crit && on)
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(110, 255, 0, 0))) g.FillRectangle(b, 4, 4, 432, 124);
                using (Pen pn = new Pen(Color.FromArgb(255, 255, 40, 40), 6f)) g.DrawRectangle(pn, 4, 4, 432, 124);
            }
            using (Painter q = new Painter(g, tc))
            {
                q.Text(t, 50, 220, 44, StringAlignment.Center);
                // 그 밑에 이 기체의 한계 (넘으면 날개가 부러짐)
                string lim = "";
                if (app.CurVneKmh > 0)
                    lim = !double.IsNaN(v) && v >= app.CurVneKmh - app.Cfg.OvsWarnKmh ? "부서짐까지 " + Math.Max(0, (int)Math.Round(app.CurVneKmh - v)) + " km/h" + (crit ? " !" : "")
                                                   : "부서짐 ≈" + (int)Math.Round(app.CurVneKmh) + " km/h";
                if (lim.Length == 0) lim = "기체 파괴 속도 미입력 (설정 > 기체별 표)";
                q.Text(lim, 24, 220, 106, StringAlignment.Center);
            }
        }
    }

    // TWS 확대: 게임 레이더 화면에서 락온한 표적 둘레를 잘라 확대해서 보여줌.
    // 창을 키우면 같은 배율로 더 넓은 곳이 보임 (확대율은 설정 창에서)
    class TwsZoomItem : HudItem
    {
        public TwsZoomItem(App a) : base(a, "twszoom", "TWS 확대 (락온 표적 중심)") { }
        public override bool StretchX { get { return true; } }
        public override bool StretchY { get { return true; } }
        protected override SizeF BaseSize { get { return new SizeF(300 * SX, 200 * SY); } }
        public override bool UseBackdrop { get { return false; } }
        public override bool HasContent { get { return Editing || app.Previewing || app.TwsLockOn; } }
        double vx = double.NaN, vy = double.NaN;   // 화면에서 보는 가운데 (부드럽게 따라감)

        // 흰 선·아이콘만 또렷하게: 밝은 점은 순백, 그 둘레 1px도 하얗게 섞어 굵게, 바탕은 어둡게
        static void BoldWhite(Bitmap b)
        {
            int w = b.Width, h = b.Height;
            BitmapData bd = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb);
            int[] px = new int[w * h];
            Marshal.Copy(bd.Scan0, px, 0, px.Length);
            bool[] wt = new bool[w * h];
            for (int i = 0; i < px.Length; i++)
            {
                int v = px[i], rr = (v >> 16) & 255, gg = (v >> 8) & 255, bb = v & 255;
                wt[i] = (bb * 114 + gg * 587 + rr * 299) / 1000 >= 175 && Math.Max(rr, Math.Max(gg, bb)) - Math.Min(rr, Math.Min(gg, bb)) < 60;
            }
            int[] o = new int[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (wt[i]) { o[i] = unchecked((int)0xFFFFFFFF); continue; }
                    bool near = (x > 0 && wt[i - 1]) || (x < w - 1 && wt[i + 1]) || (y > 0 && wt[i - w]) || (y < h - 1 && wt[i + w]);
                    int v = px[i], rr = (v >> 16) & 255, gg = (v >> 8) & 255, bb = v & 255;
                    if (near) { rr = (rr + 3 * 255) / 4; gg = (gg + 3 * 255) / 4; bb = (bb + 3 * 255) / 4; }
                    else { rr = rr * 55 / 100; gg = gg * 55 / 100; bb = bb * 55 / 100; }
                    o[i] = unchecked((int)0xFF000000) | (rr << 16) | (gg << 8) | bb;
                }
            Marshal.Copy(o, 0, bd.Scan0, o.Length);
            b.UnlockBits(bd);
        }

        protected override void Draw(Painter p, Graphics g, HudData d)
        {
            float W = BaseSize.Width, H = BaseSize.Height;
            float s = app.Cfg.Scale * Cfg.Scale * App.ResK;
            float z = Math.Max(1f, app.Cfg.TwsZoom);
            float op = Math.Max(0.1f, Math.Min(1f, app.Cfg.TwsOpacity / 100f));   // 확대 화면 불투명도
            using (SolidBrush bg = new SolidBrush(Color.FromArgb((int)(215 * op), 8, 14, 10))) g.FillRectangle(bg, 0, 0, W, H);
            RwrReader rr = app.Rwr;
            bool cursor = app.TwsCursorOn && !Editing && !app.Previewing;
            bool live = cursor || (!double.IsNaN(d.LockScopeAz) && !double.IsNaN(d.LockScopeKm) && rr.RangeKm > 0);
            if (live)
            {
                double tx, ty;
                if (cursor) { tx = app.TwsCursor.X; ty = app.TwsCursor.Y; }
                else
                {
                    double span = rr.SpanDeg;
                    double az = Math.Max(-span, Math.Min(span, d.LockScopeAz)), km = Math.Max(0, Math.Min(rr.RangeKm, d.LockScopeKm));
                    tx = rr.RX + (az + span) / (2 * span) * rr.RW; ty = rr.RY + (1 - km / rr.RangeKm) * rr.RH;
                }
                if (double.IsNaN(vx) || Math.Abs(tx - vx) > 60 || Math.Abs(ty - vy) > 60) { vx = tx; vy = ty; }
                else { vx += (tx - vx) * 0.35; vy += (ty - vy) * 0.35; }
                int sw = Math.Max(8, (int)Math.Ceiling(W * s / z)), sh = Math.Max(8, (int)Math.Ceiling(H * s / z));
                Rectangle src = new Rectangle((int)Math.Round(vx - sw / 2.0), (int)Math.Round(vy - sh / 2.0), sw, sh);
                Rectangle cut = Rectangle.Intersect(src, new Rectangle(rr.RX, rr.RY, rr.RW, rr.RH));
                float kx = W / sw, ky = H / sh;
                if (cut.Width > 0 && cut.Height > 0)
                {
                    try
                    {
                        using (Bitmap b = new Bitmap(cut.Width, cut.Height, PixelFormat.Format32bppRgb))
                        {
                            using (Graphics gb = Graphics.FromImage(b)) App.CopyRef(gb, cut.X, cut.Y, cut.Width, cut.Height);
                            if (app.Cfg.TwsBoldWhite) BoldWhite(b);
                            GraphicsState st = g.Save();
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.Half;
                            using (ImageAttributes ia = new ImageAttributes())
                            {
                                ia.SetWrapMode(WrapMode.TileFlipXY);
                                if (op < 0.999f) { ColorMatrix cmx = new ColorMatrix(); cmx.Matrix33 = op; ia.SetColorMatrix(cmx); }
                                RectangleF dst = new RectangleF((cut.X - src.X) * kx, (cut.Y - src.Y) * ky, cut.Width * kx, cut.Height * ky);
                                g.DrawImage(b, new PointF[] { dst.Location, new PointF(dst.Right, dst.Top), new PointF(dst.Left, dst.Bottom) },
                                    new RectangleF(0, 0, cut.Width, cut.Height), GraphicsUnit.Pixel, ia);
                            }
                            g.Restore(st);
                        }
                    }
                    catch { }
                }
                // 락온 표적 자리: 모서리 괄호 (커서를 따라갈 때는 게임의 "| |"가 그대로 보이므로 안 그림)
                float mx = (float)((tx - src.X) * kx), my = (float)((ty - src.Y) * ky);
                if (!cursor)
                using (Painter q = new Painter(g, Color.FromArgb(255, 214, 50)))
                {
                    const float hw = 16, L = 7;
                    q.Line(mx - hw, my - hw, mx - hw + L, my - hw); q.Line(mx - hw, my - hw, mx - hw, my - hw + L);
                    q.Line(mx + hw, my - hw, mx + hw - L, my - hw); q.Line(mx + hw, my - hw, mx + hw, my - hw + L);
                    q.Line(mx - hw, my + hw, mx - hw + L, my + hw); q.Line(mx - hw, my + hw, mx - hw, my + hw - L);
                    q.Line(mx + hw, my + hw, mx + hw - L, my + hw); q.Line(mx + hw, my + hw, mx + hw, my + hw - L);
                }
                // 보이는 범위(가로 몇 °, 세로 몇 km)
                double spanKm = sh / (double)rr.RH * rr.RangeKm;
                p.Text("세로 ±" + (spanKm / 2).ToString(spanKm < 20 ? "0.0" : "0", CultureInfo.InvariantCulture) + " km", 12, W - 6, H - 11, StringAlignment.Far);
                double ckm = cursor ? rr.RangeKm * (1 - (ty - rr.RY) / rr.RH) : d.LockScopeKm;
                if (!double.IsNaN(ckm)) p.Text(ckm.ToString("0.0", CultureInfo.InvariantCulture) + " km", 15, W - 6, 13, StringAlignment.Far);
            }
            else
            {
                vx = double.NaN;
                p.Text("락온하면 표적 둘레를 확대", 15, W / 2, H / 2, StringAlignment.Center);
            }
            p.Text("TWS ×" + z.ToString("0.#", CultureInfo.InvariantCulture), 13, 6, 13, StringAlignment.Near);
            using (Pen fr = new Pen(Color.FromArgb(170, app.ColorOf(this)), 1.5f)) g.DrawRectangle(fr, 0.75f, 0.75f, W - 1.5f, H - 1.5f);
        }
    }

    class HeadingItem : HudItem    {
        public HeadingItem(App a) : base(a, "hdg", "방위 눈금") { }
        public override bool StretchX { get { return true; } }
        protected override SizeF BaseSize { get { return new SizeF(360 * SX, 74); } }

        static string Lab(int a)
        {
            switch (a) { case 0: return "북"; case 90: return "동"; case 180: return "남"; case 270: return "서"; }
            return a.ToString();
        }

        protected override void Draw(Painter p, Graphics g, HudData d)
        {
            float W = 360 * SX, cx = W / 2, k = 4f, by = 34, half = 44 + (W - 360) / 2 / k;
            if (double.IsNaN(d.Hdg)) { p.Text("방위 ---", 18, cx, 36, StringAlignment.Center); return; }
            double h = d.Hdg;
            p.Line(8, by, W - 8, by);
            int st = (int)Math.Floor((h - half) / 5) * 5;
            for (int a = st; a <= h + half; a += 5)
            {
                float x = cx + (float)((a - h) * k);
                if (x < 8 || x > W - 8) continue;
                bool maj = ((a % 10) + 10) % 10 == 0;
                p.Line(x, by, x, maj ? by - 10 : by - 6);
                if (maj) p.Text(Lab(((a % 360) + 360) % 360), 14, x, 12, StringAlignment.Center);
            }
            p.Poly(false, new PointF(cx - 7, by + 13), new PointF(cx, by + 5), new PointF(cx + 7, by + 13));
            p.Text((((int)Math.Round(h)) % 360).ToString("000"), 19, cx, 62, StringAlignment.Center);
        }
    }

    class SpeedItem : HudItem
    {
        public SpeedItem(App a) : base(a, "spd", "속도 눈금") { }
        public override bool StretchY { get { return true; } }
        protected override SizeF BaseSize { get { return new SizeF(132, 304 * SY); } }

        protected override void Draw(Painter p, Graphics g, HudData d)
        {
            float E = 304 * (SY - 1), cy = 140 + E / 2, k = 1.2f, tx = 112, half = 120 + E / 2 / k;
            double v = d.Ias;
            p.Text("속도 km/h", 13, 62, 292 + E, StringAlignment.Center);
            if (double.IsNaN(v)) { p.Text("---", 19, 62, cy, StringAlignment.Center); return; }
            g.SetClip(new RectangleF(0, 0, 132, 278 + E));
            p.Line(tx, 8, tx, 272 + E);
            int st = (int)Math.Floor((v - half) / 10) * 10;
            for (int a = st; a <= v + half; a += 10)
            {
                if (a < 0) continue;
                float y = cy - (float)((a - v) * k);
                if (y < 8 || y > 272 + E) continue;
                bool maj = a % 50 == 0;
                p.Line(tx, y, maj ? tx - 13 : tx - 7, y);
                if (maj && Math.Abs(y - cy) > 22) p.Text(a.ToString(), 14, tx - 16, y, StringAlignment.Far);
            }
            g.ResetClip();
            // 경고: 지시대기속도 항목에 경고를 걸어 두면 빨간색으로 깜박임
            Color? ac = app.AlertColor("ias_kmh", v);
            bool warn = ac.HasValue;
            Painter pv = warn ? new Painter(g, ac.Value) : p;
            pv.Poly(true, new PointF(2, cy - 17), new PointF(84, cy - 17), new PointF(98, cy), new PointF(84, cy + 17), new PointF(2, cy + 17));
            pv.Text(((int)Math.Round(v)).ToString(), 20, 80, cy, StringAlignment.Far);
            if (warn) pv.Dispose();
        }
    }

    class AltItem : HudItem
    {
        public AltItem(App a) : base(a, "alt", "고도 눈금") { }
        public override bool StretchY { get { return true; } }
        protected override SizeF BaseSize { get { return new SizeF(150, 304 * SY); } }

        protected override void Draw(Painter p, Graphics g, HudData d)
        {
            float E = 304 * (SY - 1), cy = 140 + E / 2, k = 0.12f, tx = 20, half = 1150 + E / 2 / k;
            double v = d.Alt;
            p.Text("고도 m", 13, 75, 292 + E, StringAlignment.Center);
            if (double.IsNaN(v)) { p.Text("---", 19, 75, cy, StringAlignment.Center); return; }
            g.SetClip(new RectangleF(0, 0, 150, 278 + E));
            p.Line(tx, 8, tx, 272 + E);
            int st = (int)Math.Floor((v - half) / 100) * 100;
            for (int a = st; a <= v + half; a += 100)
            {
                float y = cy - (float)((a - v) * k);
                if (y < 8 || y > 272 + E) continue;
                bool maj = a % 500 == 0;
                p.Line(tx, y, maj ? tx + 13 : tx + 7, y);
                if (maj && Math.Abs(y - cy) > 22) p.Text(a.ToString(), 14, tx + 17, y, StringAlignment.Near);
            }
            g.ResetClip();
            Color? ac = app.AlertColor("alt_m", v);
            Painter pv = ac.HasValue ? new Painter(g, ac.Value) : p;
            pv.Poly(true, new PointF(tx + 2, cy), new PointF(tx + 16, cy - 17), new PointF(148, cy - 17), new PointF(148, cy + 17), new PointF(tx + 16, cy + 17));
            pv.Text(((int)Math.Round(v)).ToString(), 20, tx + 22, cy, StringAlignment.Near);
            if (ac.HasValue) pv.Dispose();
        }
    }

    class ClimbItem : HudItem
    {
        public ClimbItem(App a) : base(a, "fpm", "상승각") { }
        public override bool StretchY { get { return true; } }
        public override bool StretchX { get { return true; } }   // 좌우 변 = 폭만
        protected override SizeF BaseSize { get { return new SizeF(140 * SX, 264 * SY + 26); } }

        // 기수 피치: 게임의 aviahorizon_pitch (부호는 비행경로+받음각 추정값에 맞춰 고름), 없으면 추정값
        public static double NosePitch(HudData d, double gam)
        {
            double roll, aoa = d.Aoa, est = double.NaN;
            if (!d.RawInd.TryGetValue("aviahorizon_roll", out roll)) roll = 0;
            if (!double.IsNaN(gam) && !double.IsNaN(aoa)) est = gam + aoa * Math.Cos(roll * Math.PI / 180);
            double pv;
            if (d.RawInd.TryGetValue("aviahorizon_pitch", out pv) && !double.IsNaN(pv))
            {
                if (double.IsNaN(est)) return pv;
                // 계기 값(aviahorizon_pitch)은 0.2초에 한 번만 새로 와서 그대로 쓰면 뚝뚝 끊김.
                // 움직임은 자주 오는 추정값(경로각 + 받음각)으로 그리고, 계기 값과의 차이만 새 값이 올 때 천천히 맞춤
                double sp = Math.Abs(pv - est) <= Math.Abs(-pv - est) ? pv : -pv;
                if (pv != lastPv || double.IsNaN(noseBias))
                {
                    lastPv = pv;
                    double want = Math.Max(-15, Math.Min(15, sp - est));
                    noseBias = double.IsNaN(noseBias) ? want : noseBias + (want - noseBias) * 0.5;
                }
                return est + noseBias;
            }
            noseBias = double.NaN;
            return est;
        }
        static double noseBias = double.NaN, lastPv = double.NaN;

        protected override void Draw(Painter p, Graphics g, HudData d)
        {
            float E = 264 * (SY - 1), W = 140 * SX, cx = W / 2, cy = 104 + E / 2, k = 3f * (180 + E) / 180;
            float sx = SX;
            Func<float, float> X = delegate (float x) { return cx + (x - 70) * sx; };
            double tas = d.Tas / 3.6;
            bool ok = !double.IsNaN(d.Vy) && !double.IsNaN(tas) && tas > 1;
            double gam = ok ? Math.Asin(Math.Max(-1, Math.Min(1, d.Vy / tas))) * 180 / Math.PI : double.NaN;
            double nose = NosePitch(d, gam);
            const float TW = 3.4f;   // 상승각은 선을 조금 더 굵게 (사용자 요청, 기본 2.4)
            float oldW = p.Thick(TW);
            for (int a = -30; a <= 30; a += 10)
            {
                float y = cy - a * k;
                if (a == 0) { p.Line(X(20), y, X(120), y); continue; }
                float tip = a > 0 ? 6 : -6;
                p.Line(X(34), y, X(56), y); p.Line(X(84), y, X(106), y);
                p.Line(X(34), y, X(34), y + tip); p.Line(X(106), y, X(106), y + tip);
                p.Text(Math.Abs(a).ToString(), 13, X(34) - 4, y, StringAlignment.Far);
            }
            if (k >= 4.5f)   // 길게 늘이면 5° 짧은 눈금도
                for (int a = -25; a <= 25; a += 10) { float y = cy - a * k; p.Line(X(44), y, X(56), y); p.Line(X(84), y, X(96), y); }

            // 색: 비행경로 = 노랑, 기수 = 하늘색 (항목 색과 겹치면 바꿈)
            float hue = app.ColorOf(this).GetHue();
            Color pc = (hue > 35 && hue < 75) ? Color.FromArgb(255, 120, 200) : Color.FromArgb(255, 214, 50);
            Color nc = (hue > 175 && hue < 235) ? Color.White : Color.FromArgb(90, 210, 255);
            float wing = 7 + 15 * Math.Min(1f, sx);
            if (!double.IsNaN(nose))   // 기수: W 모양
            {
                float ny = cy - (float)(Math.Max(-32, Math.Min(32, nose)) * k);
                float a1 = 10 * Math.Min(1f, sx), a2 = wing;
                using (Painter q = new Painter(g, nc))
                    if (q.Thick(TW) > 0) q.Poly(false, new PointF(cx - a2, ny), new PointF(cx - a1, ny), new PointF(cx - 5, ny + 7), new PointF(cx, ny),
                        new PointF(cx + 5, ny + 7), new PointF(cx + a1, ny), new PointF(cx + a2, ny));
            }
            if (ok)   // 비행경로: 동그라미 + 날개
            {
                float my = cy - (float)(Math.Max(-32, Math.Min(32, gam)) * k);
                using (Painter q = new Painter(g, pc))
                {
                    q.Thick(TW);
                    q.Circle(cx, my, 7);
                    q.Line(cx - wing, my, cx - 7, my);
                    q.Line(cx + 7, my, cx + wing, my);
                    q.Line(cx, my - 7, cx, my - 14);
                }
            }
            bool wide = W >= 125;
            string ns = double.IsNaN(nose) ? "---" : nose.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture);
            string gs = ok ? gam.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture) : "---";
            using (Painter q = new Painter(g, nc)) q.Text((wide ? "기수 " : "") + ns + "°", 15, cx, 222 + E, StringAlignment.Center);
            using (Painter q = new Painter(g, pc)) q.Text((wide ? "경로 " : "") + gs + "°", 15, cx, 246 + E, StringAlignment.Center);
            p.Text(Painter.F(d.Vy, "0.0") + " m/s", 14, cx, 270 + E, StringAlignment.Center);
            p.Thick(oldW);
        }
    }

    // 노치 방향: 가장 가까운 적의 좌우 90°(수평)를 하늘 속 그 자리에 [ ] 로 표시. 화면 밖이면 화면 가장자리에 화살표
    // 비행장 AR: 아군(파란 활주로)·적(보라 활주로)·미베(빨간 폭탄)를 땅 위 그 자리에 + 거리. 화면 밖이면 가장자리 화살표.
    // 켜고 끄기는 첫 번째(arF0) 하나로 4개 모두
    class AirMarkItem : HudItem
    {
        readonly int idx;
        public AirMarkItem(App a, int i) : base(a, new string[] { "arF0", "arF1", "arE0", "arE1" }[i], i == 0 ? "비행장 하늘 표시 (AR)" : "비행장 하늘 표시 " + (i + 1)) { idx = i; }
        protected override SizeF BaseSize { get { return new SizeF(170, 76); } }
        public override bool UseBackdrop { get { return false; } }
        protected override bool FreeResize { get { return false; } }
        public override bool HasContent { get { HudItem f = app.FindItem("arF0"); return app.ArOn[idx] && f != null && f.Cfg.Visible; } }

        public void MoveToTarget()
        {
            float s = app.Cfg.Scale * Cfg.Scale * App.ResK;
            PointF p = app.ArPt[idx];
            int x = (int)Math.Round(p.X - Width / 2f), y = (int)Math.Round(p.Y - (8 + 50 * s));
            if (Left != x || Top != y) Location = new Point(x, y);
        }

        protected override void Draw(Painter p, Graphics g, HudData d)
        {
            bool foe = app.ArFoe[idx];
            bool mini = app.ArMini[idx];
            Color col = foe ? (mini ? Color.FromArgb(235, 20, 20) : App.FoeBaseColor) : App.HomeColor(Color.FromArgb(90, 180, 255));
            using (Painter q = new Painter(g, col))
            {
                const float cx = 85, cy = 50;
                if (app.ArScreen[idx])
                {
                    if (foe && mini) q.Bomb(cx, cy); else q.Runway(cx, cy, mini ? 1f : 1.5f);
                }
                else if (app.ArScreen[idx])
                {
                    q.Poly(false, new PointF(cx, cy - 11), new PointF(cx + 11, cy), new PointF(cx, cy + 11), new PointF(cx - 11, cy), new PointF(cx, cy - 11));
                    q.Line(cx, cy + 11, cx, cy + 17);
                }
                else
                {
                    double a = app.ArArrow[idx];
                    float ux = (float)Math.Cos(a), uy = (float)Math.Sin(a), px = -uy, py = ux;
                    q.Poly(true, new PointF(cx + ux * 16, cy + uy * 16), new PointF(cx - ux * 8 + px * 10, cy - uy * 8 + py * 10), new PointF(cx - ux * 8 - px * 10, cy - uy * 8 - py * 10));
                }
                q.Text(((int)Math.Round(app.ArKm[idx])) + " km", 15, cx, 20, StringAlignment.Center);
            }
        }
    }

    class NotchItem : HudItem
    {
        readonly int idx;   // 0 = 왼쪽, 1 = 오른쪽
        public NotchItem(App a, int i) : base(a, i == 0 ? "notchL" : "notchR", i == 0 ? "노치 (왼쪽)" : "노치 (오른쪽)") { idx = i; }
        protected override SizeF BaseSize { get { return new SizeF(150, 96); } }
        public override bool UseBackdrop { get { return false; } }
        protected override bool FreeResize { get { return false; } }
        public override bool HasContent { get { return idx == 0 && app.NotchActive && app.FindItem("notchL").Cfg.Visible; } }
        static readonly Color NColor = Color.FromArgb(255, 214, 50);

        // 표시 지점(괄호 가운데)이 계산한 화면 위치에 오도록 창을 옮김
        public void MoveToTarget()
        {
            float s = app.Cfg.Scale * Cfg.Scale * App.ResK;
            PointF p = app.NotchPt[idx];
            int x = (int)Math.Round(p.X - Width / 2f), y = (int)Math.Round(p.Y - (8 + 38 * s));
            if (Left != x || Top != y) Location = new Point(x, y);
        }

        protected override void Draw(Painter p, Graphics g, HudData d)
        {
            using (Painter q = new Painter(g, NColor))
            {
                const float cx = 75, cy = 38;
                if (app.NotchOnScreen[idx])
                {
                    const float hw = 24, hh = 18, L = 10;
                    q.Line(cx - hw, cy - hh, cx - hw + L, cy - hh); q.Line(cx - hw, cy - hh, cx - hw, cy - hh + L);
                    q.Line(cx + hw, cy - hh, cx + hw - L, cy - hh); q.Line(cx + hw, cy - hh, cx + hw, cy - hh + L);
                    q.Line(cx - hw, cy + hh, cx - hw + L, cy + hh); q.Line(cx - hw, cy + hh, cx - hw, cy + hh - L);
                    q.Line(cx + hw, cy + hh, cx + hw - L, cy + hh); q.Line(cx + hw, cy + hh, cx + hw, cy + hh - L);
                    q.Line(cx - 4, cy, cx + 4, cy);
                }
                else
                {
                    // 화면 밖: 그쪽을 가리키는 화살표
                    double a = app.NotchArrow[idx];
                    float ux = (float)Math.Cos(a), uy = (float)Math.Sin(a), px = -uy, py = ux;
                    q.Poly(true, new PointF(cx + ux * 22, cy + uy * 22), new PointF(cx - ux * 10 + px * 13, cy - uy * 10 + py * 13), new PointF(cx - ux * 10 - px * 13, cy - uy * 10 - py * 13));
                }
                q.Text("노치", 15, cx, cy + 34, StringAlignment.Center);
            }
        }
    }

    // 귀환 게이지: 막대 = 연료로 갈 수 있는 거리, 흰 눈금 = 가장 가까운 아군 비행장.
    // 막대가 눈금을 넘어 있으면 돌아갈 수 있음. 여유 많음 = 기본색, 적음 = 노랑, 모자람 = 빨강 깜빡
    class HomeBarItem : HudItem
    {
        public HomeBarItem(App a) : base(a, "homebar", "귀환 게이지") { }
        protected override SizeF BaseSize { get { return Cfg.Vertical ? new SizeF(130, 330 * SY) : new SizeF(320 * SX, 72); } }
        public override bool StretchX { get { return !Cfg.Vertical; } }
        public override bool StretchY { get { return Cfg.Vertical; } }
        public override bool UseBackdrop { get { return false; } }
        public override bool IsGauge { get { return true; } }
        public override bool HasContent { get { return app.HomeKnown; } }

        public static double EtaSec(HudData d)
        {
            return !double.IsNaN(d.HomeKm) && !double.IsNaN(d.Tas) && d.Tas > 50 ? d.HomeKm / d.Tas * 3600 : double.NaN;
        }
        public static string EtaText(HudData d)
        {
            double s = EtaSec(d);
            if (double.IsNaN(s)) return "---";
            int sec = (int)Math.Round(s);
            return sec >= 3600 ? (sec / 3600) + ":" + (sec / 60 % 60).ToString("00") + ":" + (sec % 60).ToString("00") : (sec / 60) + ":" + (sec % 60).ToString("00");
        }

        protected override void Draw(Painter p, Graphics g, HudData d)
        {
            double home = d.HomeKm, rng = d.RangeKm;
            bool hasH = !double.IsNaN(home), hasR = !double.IsNaN(rng) && !double.IsInfinity(rng);
            Color baseC = app.ColorOf(this);
            double m = hasH && hasR ? rng - home : double.NaN;
            Color c = double.IsNaN(m) ? baseC
                    : m < 0 ? (App.BlinkOn ? Color.FromArgb(255, 50, 50) : Color.FromArgb(255, 160, 160))
                    : m < Math.Max(15, home * 0.25) ? Color.FromArgb(255, 214, 50) : baseC;
            string mt = double.IsNaN(m) ? "여유 ---" : m >= 0 ? "여유 +" + (int)Math.Round(m) + " km" : "부족 −" + (int)Math.Round(-m) + " km";
            string eta = "도착 " + EtaText(d);
            // 막대 끝 = 출격할 때 실은 연료로 (지금 속도에서) 갈 수 있던 거리 → 연료를 쓴 만큼 막대가 줄어듦
            double ff = App.FuelStart > 0 && !double.IsNaN(d.Fuel) && d.Fuel > 0 ? d.Fuel / App.FuelStart : double.NaN;
            double full = hasR && !double.IsNaN(ff) && ff > 0.01 ? rng / Math.Min(1, ff) : Math.Max(hasR ? rng : 0, hasH ? home : 0) * 1.15;
            full = Math.Max(1, Math.Max(full, hasH ? home * 1.05 : 0));
            double fr = hasR ? Math.Max(0, Math.Min(1, rng / full)) : 0, hr = hasH ? Math.Min(1, home / full) : -1;
            Color white = Color.White;
            if (Cfg.Vertical)
            {
                float H = 330 * SY;
                RectangleF vb = new RectangleF(22, 8, 20, H - 76);
                using (Pen h = new Pen(Painter.Halo(c, 160), 4f)) g.DrawRectangle(h, vb.X, vb.Y, vb.Width, vb.Height);
                float fh = (float)((vb.Height - 4) * fr), fy = vb.Bottom - 2 - fh;
                if (fh > 0) using (SolidBrush b = new SolidBrush(c)) g.FillRectangle(b, vb.X + 2, fy, vb.Width - 4, fh);
                using (Pen pn = new Pen(c, 1.6f)) g.DrawRectangle(pn, vb.X, vb.Y, vb.Width, vb.Height);
                float hy = -1;
                if (hr >= 0)
                {
                    hy = vb.Bottom - (float)(vb.Height * hr);
                    using (Pen hp = new Pen(Painter.Halo(white, 160), 5f)) g.DrawLine(hp, vb.X - 6, hy, vb.Right + 4, hy);
                    using (Pen wp = new Pen(white, 2.4f)) g.DrawLine(wp, vb.X - 6, hy, vb.Right + 4, hy);
                    using (Painter q = new Painter(g, white)) q.Text("기지 " + (int)Math.Round(home), 13, vb.Right + 8, hy, StringAlignment.Near);
                }
                if (hasR && (hy < 0 || Math.Abs(fy - hy) > 22))
                    using (Painter q = new Painter(g, c)) q.Text("연료 " + (int)Math.Round(rng), 13, vb.Right + 8, fy, StringAlignment.Near);
                using (Painter q = new Painter(g, c))
                {
                    q.Text(mt, 15, 65, H - 44, StringAlignment.Center);
                    q.Text(eta, 15, 65, H - 18, StringAlignment.Center);
                }
                return;
            }
            float W = 320 * SX;
            using (Painter q = new Painter(g, c))
            {
                q.Text("귀환  " + mt, 15, 8, 11, StringAlignment.Near);
                q.Text(eta, 15, W - 8, 11, StringAlignment.Far);
            }
            RectangleF box = new RectangleF(8, 26, W - 16, 16);
            using (Pen h = new Pen(Painter.Halo(c, 160), 4f)) g.DrawRectangle(h, box.X, box.Y, box.Width, box.Height);
            float fw = (float)((box.Width - 4) * fr), fx = box.X + 2 + fw;
            if (fw > 0) using (SolidBrush b = new SolidBrush(c)) g.FillRectangle(b, box.X + 2, box.Y + 2, fw, box.Height - 4);
            using (Pen pn = new Pen(c, 1.6f)) g.DrawRectangle(pn, box.X, box.Y, box.Width, box.Height);
            float hx = -1;
            if (hr >= 0)
            {
                hx = box.X + (float)(box.Width * hr);
                using (Pen hp = new Pen(Painter.Halo(white, 160), 5f)) g.DrawLine(hp, hx, box.Y - 4, hx, box.Bottom + 2);
                using (Pen wp = new Pen(white, 2.4f)) g.DrawLine(wp, hx, box.Y - 4, hx, box.Bottom + 2);
                using (Painter q = new Painter(g, white)) q.Text("기지 " + (int)Math.Round(home) + " km", 12, Math.Max(40, Math.Min(W - 40, hx)), 58, StringAlignment.Center);
            }
            if (hasR && (hx < 0 || Math.Abs(fx - hx) > 80))
                using (Painter q = new Painter(g, c)) q.Text("연료 " + (int)Math.Round(rng) + " km", 12, Math.Max(40, Math.Min(W - 40, fx)), 58, StringAlignment.Center);
        }
    }

    // 내 기체 둘레 링 위에 미니맵 적기의 방향·거리 표시
    class RingItem : HudItem
    {
        public RingItem(App a) : base(a, "ring", "적기 방향 링") { }
        public override bool UseBackdrop { get { return false; } }
        public override bool KeepCenter { get { return true; } }
        protected override bool FreeResize { get { return false; } }
        const float M = 150;   // 링 바깥 여백: 3시·9시 쪽 "기지 N km" 글자가 잘리지 않게 (74 → 150)
        float D { get { return app.Cfg.RingDiameter; } }
        float S { get { return app.Cfg.Scale * Cfg.Scale * App.ResK; } }

        protected override bool ResizeHit(Point p)
        {
            double dx = p.X - Width / 2.0, dy = p.Y - Height / 2.0;
            double dist = Math.Sqrt(dx * dx + dy * dy), rp = D / 2 * S;
            return Math.Abs(dist - rp) <= 16;
        }

        // 화면 가운데(링 중심)는 그대로 두고 지름만 바꿈
        protected override void ResizeTo(Point screen)
        {
            Point ctr = new Point(Left + Width / 2, Top + Height / 2);
            double dx = screen.X - ctr.X, dy = screen.Y - ctr.Y;
            int nd = (int)Math.Round(2 * Math.Sqrt(dx * dx + dy * dy) / S);
            nd = Math.Max(80, Math.Min(1200, nd));
            if (nd == app.Cfg.RingDiameter) return;
            app.Cfg.RingDiameter = nd;
            Render(app.Current);
            Location = new Point(ctr.X - Width / 2, ctr.Y - Height / 2);
            Cfg.X = Left; Cfg.Y = Top;
        }
        protected override SizeF BaseSize { get { return new SizeF(D + 2 * M, D + 2 * M); } }

        // 링 바깥 글자가 화면 위·아래 끝 밖으로 나가면 링 안쪽에 씀 (예: 6시 쪽 "기지 N km")
        float FitR(float lr, float r, float c, float sy)
        {
            Rectangle sb = Screen.PrimaryScreen.Bounds;
            float sc = S, y = Top + 8 + (c + sy * lr) * sc, half = 24 * sc;
            if (y + half > sb.Bottom || y - half < sb.Top) return r - (lr - r) - 8;
            return lr;
        }

        // 레이더 표적 색: 가까움 빨강 → 주황 → 노랑 → 멀면 하늘색 (사이는 부드럽게 섞음)
        static readonly double[] RcKm = { 10, 25, 45, 70 };
        static readonly int[,] RcRgb = { { 255, 50, 50 }, { 255, 160, 40 }, { 255, 230, 80 }, { 90, 225, 255 } };
        public static Color RadarColor(double km)
        {
            if (km <= RcKm[0]) return Color.FromArgb(RcRgb[0, 0], RcRgb[0, 1], RcRgb[0, 2]);
            for (int i = 1; i < RcKm.Length; i++)
                if (km <= RcKm[i])
                {
                    double t = (km - RcKm[i - 1]) / (RcKm[i] - RcKm[i - 1]);
                    return Color.FromArgb((int)(RcRgb[i - 1, 0] + (RcRgb[i, 0] - RcRgb[i - 1, 0]) * t), (int)(RcRgb[i - 1, 1] + (RcRgb[i, 1] - RcRgb[i - 1, 1]) * t), (int)(RcRgb[i - 1, 2] + (RcRgb[i, 2] - RcRgb[i - 1, 2]) * t));
                }
            return Color.FromArgb(RcRgb[3, 0], RcRgb[3, 1], RcRgb[3, 2]);
        }

        public static Color Rainbow(double hueDeg)
        {
            double h = ((hueDeg % 360) + 360) % 360 / 60.0;
            int i = (int)h; double f = h - i;
            int q = (int)(255 * (1 - f)), t = (int)(255 * f);
            switch (i)
            {
                case 0: return Color.FromArgb(255, t, 0);
                case 1: return Color.FromArgb(q, 255, 0);
                case 2: return Color.FromArgb(0, 255, t);
                case 3: return Color.FromArgb(0, q, 255);
                case 4: return Color.FromArgb(t, 0, 255);
                default: return Color.FromArgb(255, 0, q);
            }
        }

        public static Color DistColor(double km, Settings c)
        {
            if (km <= c.NearKm) return Color.FromArgb(255, 70, 70);
            if (km <= c.FarKm) return Color.FromArgb(255, 160, 40);
            return Color.FromArgb(255, 225, 90);
        }

        protected override void Draw(Painter p, Graphics g, HudData d)
        {
            float c = D / 2 + M, r = D / 2;
            // 원은 그리지 않음 (편집 모드에서만 위치 맞추기용으로 흐리게)
            if (Editing)
            {
                // 이 원을 끌면 크기 조절 (잡기 쉽게 굵게)
                using (Pen gp = new Pen(Color.FromArgb(70, 255, 255, 255), 14f)) g.DrawEllipse(gp, c - r, c - r, 2 * r, 2 * r);
                using (Pen gp = new Pen(Color.FromArgb(230, 255, 255, 255), 2f))
                {
                    gp.DashStyle = DashStyle.Dash;
                    g.DrawEllipse(gp, c - r, c - r, 2 * r, 2 * r);
                }
                using (Painter q = new Painter(g, Color.White))
                    q.Text("원 테두리를 끌면 크기 · 빈 곳을 끌면 이동  (" + (int)D + " px)", 13, c, c, StringAlignment.Center);
            }
            // 게임 RWR 그림을 먼저 깔고, 좌우 눈금은 그 바깥에
            bool mirrored = app.Cfg.RwrMirror && !app.Previewing && app.Rwr.DrawMirror(g, c, c, r);
            // 상하좌우 눈금 (앞 0° · 오른쪽 90° · 뒤 180° · 왼쪽 270°)
            // 굵은 흰 막대 + 검은 테두리 (밝은 하늘에서도 잘 보이게)
            using (Pen dk = new Pen(Color.FromArgb(190, 0, 0, 0), 10f))
            using (Pen wt = new Pen(Color.FromArgb(255, 255, 255, 255), 5f))
            {
                dk.StartCap = dk.EndCap = LineCap.Round;
                wt.StartCap = wt.EndCap = LineCap.Round;
                // 안쪽: 좌우 눈금 (RWR 겹치기를 쓰면 그 위에 RWR 글자가 그대로 나옴)
                float a0 = r * 0.42f, a1 = r * 0.42f + 26;
                if (mirrored) { a0 = app.Rwr.MirrorRadius + 10; a1 = a0 + 26; }
                // 좌우 눈금도 사용자 요청으로 삭제 (그리지 않음)
            }
            int n = 0;
            foreach (KeyValuePair<double, double> e in d.Enemies)
            {
                if (e.Value > app.Cfg.RingMaxKm) continue;
                if (++n > 10) break;
                double a = (e.Key + App.RingRot) * Math.PI / 180;
                float sx = (float)Math.Sin(a), sy = (float)-Math.Cos(a);
                float px = -sy, py = sx; // 수직 방향
                PointF tip = new PointF(c + sx * (r + 16), c + sy * (r + 16));
                PointF b1 = new PointF(c + sx * (r - 2) + px * 8, c + sy * (r - 2) + py * 8);
                PointF b2 = new PointF(c + sx * (r - 2) - px * 8, c + sy * (r - 2) - py * 8);
                using (Painter q = new Painter(g, DistColor(e.Value, app.Cfg)))
                {
                    q.Poly(true, tip, b1, b2);
                    StringAlignment al = sx > 0.35f ? StringAlignment.Near : sx < -0.35f ? StringAlignment.Far : StringAlignment.Center;
                    float lr = FitR(r + 34, r, c, sy);
                    string t = e.Value < 10 ? e.Value.ToString("0.0", CultureInfo.InvariantCulture) + " km" : ((int)Math.Round(e.Value)) + " km";
                    q.Text(t, 15, c + sx * lr, c + sy * lr, al);
                }
            }
            // 아군 비행장 전부: 파란 활주로 + 거리 (설정 > 링 표시에서 켜고 끔). 가장 가까운 곳이 진하게
            // 먼 곳부터 그려 가장 가까운 기지가 위로. 연료가 모자라 무지개로 깜빡일 땐 적 기지·미베보다도 위에 그림
            Action drawHomes = delegate
            {
                List<double[]> hms = new List<double[]>(d.Homes);
                hms.Sort(delegate (double[] p1, double[] p2) { return p2[0].CompareTo(p1[0]); });
                foreach (double[] hm in hms)
                {
                    bool mini = HudData.IsMini(hm);
                    if (mini && !app.Cfg.MiniBases) continue;
                    bool nearest = !mini && hm[0] == d.HomeKm;
                    double a = (hm[1] + App.RingRot) * Math.PI / 180;
                    float sx = (float)Math.Sin(a), sy = (float)-Math.Cos(a);
                    // 기지는 모두 미베와 같은 안쪽 링에 (r - 36), 글자는 더 안쪽 (r - 50)
                    float hx = c + sx * (r - 36), hy = c + sy * (r - 36);
                    using (Painter q = new Painter(g, App.HomeColor(nearest ? Color.FromArgb(90, 180, 255) : Color.FromArgb(70, 130, 190))))
                    {
                        q.Runway(hx, hy, mini ? 0.7f : 1f);   // 우리 기지 = 파란 활주로
                        StringAlignment al = sx > 0.35f ? StringAlignment.Far : sx < -0.35f ? StringAlignment.Near : StringAlignment.Center;
                        float li = r - 50;
                        q.Text(((int)Math.Round(hm[0])) + " km", 14, c + sx * li, c + sy * li + (Math.Abs(sx) < 0.35f ? (sy < 0 ? 12 : -12) : 0), al);
                    }
                }
            };
            bool homesOn = d.Homes.Count > 0 && app.Cfg.RingHomes;
            if (homesOn && !App.FuelShort) drawHomes();
            // 적 비행장: 보라 활주로 + 거리
            // 미베(적 미니베이스): 링 안쪽에 그림 (바깥 표시와 안 겹치게). 가장 가까운 곳 = 진한 빨강, 나머지 = 연한 빨강
            double nearMini = double.MaxValue;
            foreach (double[] fb in d.FoeBases) if (HudData.IsMini(fb) && !HudData.Taken(fb) && fb[0] < nearMini) nearMini = fb[0];
            // 먼 곳부터 그려서 가장 가까운 곳이 맨 위(앞)에 오게 (겹칠 때 가까운 미베 글자가 보이게)
            List<double[]> fbs = new List<double[]>(d.FoeBases);
            // 적 기지(활주로)를 먼저, 미베(폭탄)를 나중에 그려 폭탄이 활주로에 안 가려지게. 각각 먼 곳부터
            fbs.Sort(delegate (double[] p1, double[] p2) { int m1 = HudData.IsMini(p1) ? 1 : 0, m2 = HudData.IsMini(p2) ? 1 : 0; return m1 != m2 ? m1 - m2 : p2[0].CompareTo(p1[0]); });
            if (app.Cfg.RingFoeBases)
                foreach (double[] fb in fbs)
                {
                    bool mini = HudData.IsMini(fb);
                    if (mini && !app.Cfg.MiniBases) continue;
                    double a = (fb[1] + App.RingRot) * Math.PI / 180;
                    float sx = (float)Math.Sin(a), sy = (float)-Math.Cos(a);
                    float mr = r - 36;   // 적 기지도 미베와 같은 안쪽 링
                    float hx = c + sx * mr, hy = c + sy * mr;
                    bool taken = mini && HudData.Taken(fb);   // 아군이 나보다 가까움 → 검은 폭탄 + 빨간 X
                    Color fc = !mini ? App.FoeBaseColor : taken ? Color.Black : fb[0] == nearMini ? Color.FromArgb(235, 20, 20) : Color.FromArgb(255, 150, 150);
                    using (Painter q = new Painter(g, fc))
                    {
                        if (mini)
                        {
                            q.Bomb(hx, hy, taken ? 255 : 90);   // 미베 = 항공 폭탄 모양
                            if (taken)
                                using (Painter xq = new Painter(g, Color.FromArgb(255, 40, 40)))
                                {
                                    xq.Line(hx - 8, hy - 8, hx + 8, hy + 8);
                                    xq.Line(hx - 8, hy + 8, hx + 8, hy - 8);
                                }
                        }
                        else q.Runway(hx, hy, 1f);   // 적 기지 = 보라 활주로 (적기·미베 빨강과 안 헷갈리게)
                        string lbl = ((int)Math.Round(fb[0])) + " km";   // 이름 없이 거리만 (모양·색으로 구분)
                        // 글자는 표시보다 더 안쪽, 가운데 쪽으로
                        StringAlignment ali = sx > 0.35f ? StringAlignment.Far : sx < -0.35f ? StringAlignment.Near : StringAlignment.Center;
                        float li = r - 50;
                        q.Text(lbl, 14, c + sx * li, c + sy * li + (Math.Abs(sx) < 0.35f ? (sy < 0 ? 12 : -12) : 0), ali);
                    }
                }
            if (homesOn && App.FuelShort) drawHomes();
            // 레이더 추적 표적: 하늘색 마름모 + 거리. 오래될수록 흐려짐 (링 표시만 끌 수 있음 · TWS 확대는 그대로)
            int rn = 0;
            foreach (double[] t in d.Radar)
            {
                if (!app.Cfg.RingRadarMarks) break;
                if (++rn > 12) break;
                double a = (t[0] + App.RingRot) * Math.PI / 180;
                float sx = (float)Math.Sin(a), sy = (float)-Math.Cos(a);
                float px = -sy, py = sx;
                // 가까울수록 링 안쪽, 멀수록 바깥쪽 (레이더 화면 맨 위 거리 = 바깥 끝)
                double kf = Math.Max(0, Math.Min(1.15, t[1] / Math.Max(10, app.Cfg.RadarRangeKm)));
                float rr = r - 44 + (float)(kf * 90);
                PointF p1 = new PointF(c + sx * (rr + 11), c + sy * (rr + 11));
                PointF p2 = new PointF(c + sx * rr + px * 8, c + sy * rr + py * 8);
                PointF p3 = new PointF(c + sx * (rr - 11), c + sy * (rr - 11));
                PointF p4 = new PointF(c + sx * rr - px * 8, c + sy * rr - py * 8);
                double hold = Math.Max(5, app.Cfg.RadarHoldSec);
                // TWS에서 3초 넘게 안 잡힌(소실된) 표적은 바로 반투명, 이후 점점 더 흐리게
                int alpha = t[2] < 3 ? 255 : (int)Math.Max(45, 120 - (t[2] - 3) / (hold - 3) * 75);
                bool isLock = t.Length > 3 && t[3] > 0;
                if (isLock) continue;   // 락온 표적 무지개 표시는 사용자 요청으로 뺌 (같은 표적은 일반 레이더 표시로 나옴)
                if (isLock)
                {
                    // 지금 락온한 표적: 무지개색으로 바뀌며 반짝이는 큰 마름모 + 원 + 정확한 거리
                    Color rc = Rainbow(Environment.TickCount / 4.0);
                    float k2 = 1.6f + 0.25f * (float)Math.Sin(Environment.TickCount / 120.0);
                    PointF q1 = new PointF(c + sx * (rr + 11 * k2), c + sy * (rr + 11 * k2));
                    PointF q2 = new PointF(c + sx * rr + px * 8 * k2, c + sy * rr + py * 8 * k2);
                    PointF q3 = new PointF(c + sx * (rr - 11 * k2), c + sy * (rr - 11 * k2));
                    PointF q4 = new PointF(c + sx * rr - px * 8 * k2, c + sy * rr - py * 8 * k2);
                    using (Painter q = new Painter(g, rc))
                    {
                        q.Poly(true, q1, q2, q3, q4);
                        using (Pen cp = new Pen(rc, 3f)) g.DrawEllipse(cp, c + sx * rr - 26, c + sy * rr - 26, 52, 52);
                        StringAlignment al2 = sx > 0.35f ? StringAlignment.Near : sx < -0.35f ? StringAlignment.Far : StringAlignment.Center;
                        float lr2 = rr + 40;
                        q.Text("LOCK " + t[1].ToString("0.0", CultureInfo.InvariantCulture) + " km", 16, c + sx * lr2, c + sy * lr2, al2);
                    }
                    continue;
                }
                using (Painter q = new Painter(g, Color.FromArgb(alpha, RadarColor(t[1]))))
                {
                    if (t[2] < 3) q.Poly(true, p1, p2, p3, p4); else q.Poly(false, p1, p2, p3, p4);
                    StringAlignment al = sx > 0.35f ? StringAlignment.Near : sx < -0.35f ? StringAlignment.Far : StringAlignment.Center;
                    float lr = rr + 28;
                    q.Text(((int)Math.Round(t[1])) + " km", 14, c + sx * lr, c + sy * lr, al);
                }
            }
            // RWR 적기 (레이더를 켠 적, 방향만): 링 바깥쪽 속 빈 주황 삼각형 + "RWR"
            foreach (double pa in d.RwrPlanes)
            {
                double a = pa * Math.PI / 180;
                float sx = (float)Math.Sin(a), sy = (float)-Math.Cos(a);
                float px = -sy, py = sx;
                PointF tip = new PointF(c + sx * (r + 18), c + sy * (r + 18));
                PointF b1 = new PointF(c + sx * (r - 2) + px * 10, c + sy * (r - 2) + py * 10);
                PointF b2 = new PointF(c + sx * (r - 2) - px * 10, c + sy * (r - 2) - py * 10);
                using (Painter q = new Painter(g, Color.FromArgb(255, 170, 40)))
                {
                    q.Poly(false, tip, b1, b2);
                    float lr = FitR(r + 36, r, c, sy);
                    StringAlignment al = sx > 0.35f ? StringAlignment.Near : sx < -0.35f ? StringAlignment.Far : StringAlignment.Center;
                    q.Text("RWR", 13, c + sx * lr, c + sy * lr, al);
                }
            }
            // 미사일 (RWR에서 읽은 방향·거리): 가운데를 향하는 빨간 화살표 + MSL
            // RWR처럼 가까울수록 링 가운데 쪽, 멀수록 테두리 쪽. 깜박이지 않고, 잠깐 안 보이면 흐려짐
            for (int i = 0; i < d.Missiles.Count; i++)
            {
                double a = d.Missiles[i] * Math.PI / 180;
                double fr = i < d.MissileR.Count ? d.MissileR[i] : 1;
                double age = i < d.MissileAge.Count ? d.MissileAge[i] : 0;
                int alpha = age < 0.5 ? 255 : (int)Math.Max(110, 255 - (age - 0.5) / 1.5 * 145);
                float sx = (float)Math.Sin(a), sy = (float)-Math.Cos(a);
                float px = -sy, py = sx;
                // 눈금 바깥 ~ 링 테두리 안쪽 사이에. RWR에서 읽는 거리 비율은 대개 0.2~0.35라 0.15~0.6을 이 띠 전체로 펼침
                float tipMin = r * 0.42f + 40, tipMax = Math.Max(tipMin, r - 62);
                float tipR = tipMin + (float)(Math.Max(0, Math.Min(1, (fr - 0.15) / 0.45)) * (tipMax - tipMin));
                float tailR = tipR + 52;
                PointF tip = new PointF(c + sx * tipR, c + sy * tipR);
                PointF hb = new PointF(c + sx * (tipR + 20), c + sy * (tipR + 20));
                using (Painter q = new Painter(g, Color.FromArgb(alpha, 255, 35, 35)))
                {
                    q.Line(c + sx * tailR, c + sy * tailR, hb.X, hb.Y);
                    q.Poly(true, tip, new PointF(hb.X + px * 12, hb.Y + py * 12), new PointF(hb.X - px * 12, hb.Y - py * 12));
                    float mr = tipR + 30;
                    q.Text("MSL", 16, c + sx * mr + px * 34, c + sy * mr + py * 34, StringAlignment.Center);
                }
            }
        }
    }

    // ---------------- 표시 항목 목록 (WTRTI 항목 + 새 항목) ----------------
    delegate double ValFn(HudData d);

    class IndDef
    {
        public string Id, Name, Unit, Fmt, Graphic; // Graphic = 그래픽 창 이름 (없으면 null)
        public bool TimeFmt, TextOk = true;
        public ValFn Get;
        public Func<double, string> Words;   // 숫자 대신 말로 보여 줄 때 (예: 접힘·펼침)

        public string Format(HudData d)
        {
            double v = Get(d);
            if (Words != null) return double.IsNaN(v) ? "---" : Words(v);
            if (Id == "ab_time" && double.IsNaN(v)) return "AB 켜면 계산";
            if (double.IsNaN(v) || double.IsInfinity(v)) return TimeFmt ? "--:--" : "---";
            if (TimeFmt)
            {
                int x = (int)Math.Max(0, v);
                if (x >= 3600) return string.Format("{0}:{1:00}:{2:00}", x / 3600, (x / 60) % 60, x % 60);
                return string.Format("{0}:{1:00}", x / 60, x % 60);
            }
            string s = v.ToString(Fmt, CultureInfo.InvariantCulture);
            return Unit.Length == 0 ? s : (Unit == "°" || Unit == "%" ? s + Unit : s + " " + Unit);
        }
    }

    static class Inds
    {
        public static readonly List<IndDef> All = new List<IndDef>();
        static readonly Dictionary<string, IndDef> byId = new Dictionary<string, IndDef>();
        public static IndDef Find(string id) { IndDef x; return byId.TryGetValue(id, out x) ? x : null; }

        static double R(HudData d, string k) { double v; return d.Raw.TryGetValue(k, out v) ? v : double.NaN; }
        static double RI(HudData d, string k) { double v; return d.RawInd.TryGetValue(k, out v) ? v : double.NaN; }
        static double Sum(HudData d, string pre, string post)
        {
            double t = 0; bool any = false;
            for (int i = 1; i <= 8; i++) { double v; if (d.Raw.TryGetValue(pre + i + post, out v)) { t += v; any = true; } }
            return any ? t : double.NaN;
        }
        static double Gs(HudData d) { double t = d.Tas, vy = d.Vy * 3.6; return Math.Sqrt(Math.Max(0, t * t - vy * vy)); }
        static double Fpa(HudData d) { double t = d.Tas / 3.6; return t > 1 ? Math.Asin(Math.Max(-1, Math.Min(1, d.Vy / t))) * 180 / Math.PI : double.NaN; }
        static double TurnRate(HudData d)
        {
            double v = d.Tas / 3.6, n = d.G;
            if (double.IsNaN(v) || v < 20 || double.IsNaN(n) || n <= 1) return double.NaN;
            return 9.81 * Math.Sqrt(n * n - 1) / v * 180 / Math.PI;
        }
        static double TurnRad(HudData d)
        {
            double v = d.Tas / 3.6, n = d.G;
            if (double.IsNaN(v) || v < 20 || double.IsNaN(n) || n <= 1.05) return double.NaN;
            return v * v / (9.81 * Math.Sqrt(n * n - 1));
        }

        // 표시 항목 표에서 항목 이름에 마우스를 올리면 나오는 설명
        static readonly Dictionary<string, string> desc = new Dictionary<string, string>();
        public static string Desc(string id) { string t; return desc.TryGetValue(id, out t) ? t : null; }
        static void D(string t, params string[] ids) { foreach (string id in ids) desc[id] = t; }
        static void InitDesc()
        {
            D("계기판 속도계가 보여 주는 속도입니다.\n공기를 얼마나 세게 받는지를 나타내서, 기체 파괴 속도·실속 속도·조종이 무거워지는 정도가 모두 이 속도 기준입니다.\n높이 올라갈수록 실제 속도(TAS)보다 낮게 나옵니다.\n그림을 켜면 속도 창이 나오고, 기체 파괴 속도에 가까워지면 빨갛게 경고합니다.", "ias_kmh", "ias_mph", "ias_kt");
            D("공기에 대한 실제 속도입니다.\n낮은 곳에서는 지시속도(IAS)와 거의 같고, 높이 올라갈수록 IAS보다 커집니다.\n적에게 다가가는 속도나 미사일이 닿는 거리를 생각할 때는 이 속도가 맞습니다.", "tas_kmh", "tas_mph", "tas_kt");
            D("땅 위를 수평으로 나아가는 속도입니다.\n실제 속도(TAS)에서 위아래로 움직이는 부분을 뺀 값이라, 급상승·급강하 중에는 TAS보다 작습니다.", "gs_kmh");
            D("소리 속도의 몇 배인지입니다. 1.00을 넘으면 초음속입니다.\n높이 올라갈수록 같은 km/h에서도 마하가 커집니다.", "mach");
            D("바다 높이(해수면)를 기준으로 한 내 높이입니다.", "alt_m", "alt_ft");
            D("바로 아래 땅이나 바다까지의 높이입니다.\n산 위를 날 때는 고도보다 작게 나와서, 낮게 날 때 땅에 부딪히지 않게 보는 값입니다.\n(레이더 고도계가 있는 기체만 나옵니다)", "ralt_m");
            D("기수가 향한 방위입니다.\n0 = 북, 90 = 동, 180 = 남, 270 = 서", "hdg");
            D("기체가 실제로 움직이는 방향이 수평에서 몇 도 위·아래인지입니다.\n+ 이면 올라가는 중, - 이면 내려가는 중입니다.\n그림을 켜면 화면에 비행 경로 표시가 나옵니다.", "fpa");
            D("기수가 수평에서 몇 도 들려 있는지입니다. (상승각 + 받음각으로 계산)\n기수는 위를 보는데 상승각이 작으면, 공기를 세게 받으며 미끄러지듯 날고 있다는 뜻입니다.", "nose");
            D("기수 방향과 실제로 나아가는 방향의 차이입니다.\n크게 당길수록 커지고, 선회는 잘 되지만 속도가 빨리 떨어집니다.\n너무 커지면 실속(날개가 힘을 잃음)합니다.", "aoa");
            D("기체가 옆으로 미끄러지며 나는 각도입니다.\n러더를 밟거나 비틀어 날 때 커집니다. 0에 가까울수록 깔끔하게 나는 것입니다.", "aos");
            D("날개가 좌우로 기울어진 각도입니다. (게임 계기의 자세계 값 · 일부 기체만 나옵니다)", "roll");
            D("기수가 위아래로 들린 각도입니다. (게임 계기의 자세계 값 · 일부 기체만 나옵니다)", "pitch");
            D("1초(또는 1분)에 얼마나 올라가는지입니다. - 이면 내려가는 중입니다.", "vy", "vy_fpm");
            D("몸과 기체가 받는 힘이 평소(1G)의 몇 배인지입니다.\n수평으로 날면 1G, 세게 당길수록 커집니다.\n너무 크면 조종사가 기절하거나 날개가 부러질 수 있습니다.\n그림을 켜면 블랙아웃 게이지가 나옵니다. 편집 모드에서 게이지를 우클릭하면 가로/세로를 바꿀 수 있습니다.", "g");
            D("1초에 속도가 얼마나 빨라지는지입니다. - 이면 느려지는 중입니다.", "accel");
            D("1초에 몇 도씩 옆으로 구르는지입니다.", "rollrate");
            D("1초에 몇 도씩 방향을 바꾸는지입니다. 클수록 빨리 돌아갑니다.\n지금 G와 속도로 계산합니다.", "turnrate");
            D("지금처럼 돌 때 그리는 원의 반지름입니다. 작을수록 좁게 돌아갑니다.", "turnrad");
            D("높이와 속도를 합친 에너지입니다. (무게 1kg당)\n클수록 싸울 때 쓸 수 있는 여유(올라가거나 빨라질 힘)가 많습니다.", "energy");
            D("지금 에너지(높이+속도)가 늘고 있는지 줄고 있는지입니다.\n+ 이면 이대로 계속 빨라지거나 올라갈 수 있고, - 이면 속도나 높이를 잃고 있습니다.", "sep");
            D("스로틀을 얼마나 밀었는지입니다. 100%를 넘으면 WEP·애프터버너입니다.", "thr");
            D("플랩이 얼마나 내려와 있는지입니다. (0% = 접힘)", "flaps");
            D("랜딩기어가 얼마나 내려와 있는지입니다. (0% = 접힘, 100% = 다 내려옴)", "gear");
            D("에어브레이크가 얼마나 펴져 있는지입니다.", "airbrake");
            D("플랩이 어느 단계인지 보여 줍니다: 접힘 / 전투 / 이륙 / 착륙.\n그림 칸에 키를 정하면 그 키를 누를 때마다 접힘 → 전투 → 이륙 → 착륙 → 접힘 순서로 바뀝니다 (출격할 때 접힘).\n기체마다 있는 단계가 다르면 설정 > 기타 > 플랩 단계에서 그 기체에 맞게 고릅니다 (예: 접힘 · 이륙).\n키를 안 정하면 게임이 알려 주는 플랩 % 로 어림합니다 (빠를 때는 게임이 플랩을 올려서 접힘으로 나옴).", "flaps_state");
            D("게임의 받음각 제한이 켜져 있는지 보여 줍니다.\n게임은 이 값을 알려 주지 않아서, 이 줄의 그림 칸에 정한 키를 누를 때마다 켜짐↔꺼짐을 바꿔 기억합니다.\n그림 칸을 누르고 게임에서 쓰는 키를 누르면 정해집니다 (Esc 취소, Delete 지우기).\n출격할 때마다 \"기타\" 탭에 정한 처음 상태로 돌아갑니다. 키를 안 정하면 --- 로 나옵니다.", "aoa_lim");
            D("에어브레이크가 접혀 있는지 펼쳐져 있는지 보여 줍니다.\n그림 칸에 키를 정하면 그 키를 누를 때마다 접힘 ↔ 펼침으로 바뀝니다 (출격할 때 접힘).\n키를 안 정하면 게임이 알려 주는 값으로 보여 주고, 펼쳐져 있으면 몇 % 펴졌는지도 나옵니다.", "airbrake_state");
            D("조종면(에일러론·엘리베이터·러더)이 얼마나 움직였는지입니다.", "aileron", "elevator", "rudder");
            D("엔진 회전수입니다.", "rpm");
            D("엔진 출력(마력)입니다. 엔진이 여러 개면 모두 더한 값입니다. (프로펠러기)", "power");
            D("엔진이 미는 힘(kgf)입니다. 엔진이 여러 개면 모두 더한 값입니다. (제트기)", "thrust");
            D("프로펠러가 엔진 힘을 얼마나 잘 쓰고 있는지입니다.", "efficiency");
            D("프로펠러 날개의 각도입니다.", "prop_pitch");
            D("엔진이 빨아들이는 공기의 압력입니다. (과급기가 있는 피스톤 엔진)", "manifold");
            D("엔진·오일·냉각수 온도입니다. 너무 오르면 엔진이 고장 나니, 라디에이터를 열거나 스로틀을 줄이세요.", "head_temp", "oil_temp", "water_temp");
            D("연료와 공기를 섞는 비율입니다.", "mixture");
            D("라디에이터가 얼마나 열려 있는지입니다. 열수록 잘 식지만 공기 저항이 늘어납니다.", "radiator");
            D("남은 연료입니다.", "fuel_kg", "fuel_pct");
            D("지금처럼 연료를 쓰면 연료가 바닥날 때까지 남은 시간입니다.\n스로틀을 잠깐 바꿔도 크게 튀지 않게, 연료 소모량을 10여 초에 걸쳐 천천히 따라갑니다.", "fuel_time");
            D("지금 속도와 연료 소모로 앞으로 날아갈 수 있는 거리입니다.", "range");
            D("애프터버너를 계속 켜 두면 연료가 바닥날 때까지 남은 시간입니다.\n기체마다 애프터버너 연료 소모량을 자동으로 재서 저장합니다. 처음 타는 기체는 애프터버너를 한 번 켜야 계산됩니다.", "ab_time");
            D("미니맵에 보이는 적 중 가장 가까운 적까지의 거리입니다.\n(적기 링·레이더 탭의 \"미니맵 적기 표시\"를 켜야 나옵니다)", "enemy_near");
            D("가장 가까운 아군 비행장(활주로 800 m 이상)까지의 거리입니다.\n그림을 켜면 귀환 게이지(막대 = 갈 수 있는 거리, 흰 눈금 = 비행장)가 나옵니다.\n링의 아군 기지(파란 활주로)는 설정 > 적기 링·레이더 > 비행장 표시에서 따로 켜고 끕니다.", "home_km");
            D("지금 속도(진대기속도)로 가장 가까운 아군 비행장까지 곧장 가면 걸리는 시간입니다.", "home_eta");
            D("남은 연료로 갈 수 있는 거리에서 비행장까지 거리를 뺀 값입니다. - 이면 연료가 모자랍니다.\n그림을 켜면 귀환 게이지가 나옵니다: 막대 = 갈 수 있는 거리, 흰 눈금 = 비행장.\n편집 모드에서 게이지를 우클릭하면 가로/세로를 바꿀 수 있습니다.", "home_margin");
            D("아군 비행장(파란 활주로)·적 비행장(보라 활주로)·미베(빨간 폭탄)를 게임 화면 속 실제 자리에 거리와 함께 띄웁니다. 아군·적 가까운 곳 2개씩입니다 (아군이 먼저 간 미베는 뺌).\n화면 밖에 있으면 가장자리 화살표로 방향을 알려 줍니다.\n게임 오른쪽 위 나침반의 시야 부채꼴을 읽어서, 시점을 돌려도 따라갑니다.\n그림 스위치로 켜고 끕니다.", "ar_base");
            D("화면 가운데 원에 적기 방향과 거리를 표시합니다. (미니맵 정보)\n링 크기·거리 색은 적기 링·레이더 탭에서 바꿉니다.", "ring");
        }

        static void A(string id, string name, string unit, string fmt, ValFn f, string graphic)
        {
            IndDef x = new IndDef();
            x.Id = id; x.Name = name; x.Unit = unit; x.Fmt = fmt; x.Get = f; x.Graphic = graphic;
            All.Add(x); byId[id] = x;
        }
        // 상태를 말로 보여 주는 항목 (값은 % 그대로라 경고 기준값도 % 로 넣으면 됨)
        static void W(string id, string name, ValFn f, Func<double, string> words)
        {
            A(id, name, "", "0", f, null);
            byId[id].Words = words;
        }
        static string FlapWords(double v)
        {
            int p = (int)Math.Round(v);
            if (p <= 0) return "접힘";
            if (p < 25) return "전투 " + p + "%";
            if (p < 80) return "이륙 " + p + "%";
            return "착륙 " + p + "%";
        }

        static void T(string id, string name, ValFn f)
        {
            A(id, name, "", "", f, null);
            byId[id].TimeFmt = true;
        }

        static Inds()
        {
            InitDesc();
            A("alt_m", "고도", "m", "0", delegate (HudData d) { return d.Alt; }, "alt");
            A("alt_ft", "고도", "ft", "0", delegate (HudData d) { return d.Alt * 3.28084; }, null);
            A("ralt_m", "레이더 고도", "m", "0", delegate (HudData d) { return RI(d, "radio_altitude"); }, null);
            A("hdg", "나침반(방위)", "°", "000", delegate (HudData d) { return d.Hdg; }, "hdg");
            A("ias_kmh", "지시대기속도(IAS)", "km/h", "0", delegate (HudData d) { return d.Ias; }, "spd");
            A("ias_mph", "지시대기속도(IAS)", "mph", "0", delegate (HudData d) { return d.Ias * 0.621371; }, null);
            A("ias_kt", "지시대기속도(IAS)", "노트", "0", delegate (HudData d) { return d.Ias * 0.539957; }, null);
            A("tas_kmh", "진대기속도(TAS)", "km/h", "0", delegate (HudData d) { return d.Tas; }, null);
            A("tas_mph", "진대기속도(TAS)", "mph", "0", delegate (HudData d) { return d.Tas * 0.621371; }, null);
            A("tas_kt", "진대기속도(TAS)", "노트", "0", delegate (HudData d) { return d.Tas * 0.539957; }, null);
            A("gs_kmh", "수평 속도", "km/h", "0", Gs, null);
            A("mach", "마하", "", "0.00", delegate (HudData d) { return d.Mach; }, null);
            A("aoa", "받음각", "°", "0.0", delegate (HudData d) { return d.Aoa; }, null);
            A("aos", "옆미끄럼각", "°", "0.0", delegate (HudData d) { return R(d, "AoS, deg"); }, null);
            A("roll", "롤 각", "°", "0", delegate (HudData d) { return RI(d, "aviahorizon_roll"); }, null);
            A("pitch", "피치 각", "°", "0", delegate (HudData d) { return RI(d, "aviahorizon_pitch"); }, null);
            A("fpa", "상승각(비행경로)", "°", "0.0", Fpa, "fpm");
            A("nose", "기수각(피치)", "°", "0.0", delegate (HudData d) { return ClimbItem.NosePitch(d, Fpa(d)); }, null);
            A("vy", "상승률", "m/s", "0.0", delegate (HudData d) { return d.Vy; }, null);
            A("vy_fpm", "상승률", "ft/min", "0", delegate (HudData d) { return d.Vy * 196.85; }, null);
            A("accel", "가속도", "m/s²", "0.0", delegate (HudData d) { return d.Accel; }, null);
            A("g", "하중 배수(G)", "", "0.0", delegate (HudData d) { return d.G; }, "gbar");
            A("rollrate", "롤 속도", "°/s", "0", delegate (HudData d) { return R(d, "Wx, deg/s"); }, null);
            A("turnrate", "선회율", "°/s", "0.0", TurnRate, null);
            A("turnrad", "선회 반경", "m", "0", TurnRad, null);
            A("energy", "비에너지", "J/kg", "0", delegate (HudData d) { double v = d.Tas / 3.6; return 9.81 * d.Alt + v * v / 2; }, null);
            A("sep", "비잉여 출력(SEP)", "m/s", "0", delegate (HudData d) { return d.Sep; }, null);
            A("thr", "스로틀", "%", "0", delegate (HudData d) { return d.Thr; }, null);
            A("flaps", "플랩", "%", "0", delegate (HudData d) { return R(d, "flaps, %"); }, null);
            A("gear", "랜딩기어", "%", "0", delegate (HudData d) { return R(d, "gear, %"); }, null);
            A("airbrake", "에어브레이크", "%", "0", delegate (HudData d) { return R(d, "airbrake, %"); }, null);
            W("flaps_state", "플랩 상태", delegate (HudData d) { return App.FlapKeyMode ? App.FlapStage : R(d, "flaps, %"); },
                delegate (double v) { return App.FlapKeyMode ? App.FlapSeq[Math.Max(0, Math.Min(App.FlapSeq.Length - 1, (int)v))] : FlapWords(v); });
            W("aoa_lim", "받음각 제한", delegate (HudData d) { return App.AoaLimState; }, delegate (double v) { return v >= 0.5 ? "켜짐" : "꺼짐"; });
            W("airbrake_state", "에어브레이크 상태", delegate (HudData d) { return App.AbKeyMode ? App.AbOn : R(d, "airbrake, %"); },
                delegate (double v) { int p = (int)Math.Round(v); return App.AbKeyMode ? (p > 0 ? "펼침" : "접힘") : p <= 0 ? "접힘" : "펼침 " + p + "%"; });
            A("aileron", "에일러론", "%", "0", delegate (HudData d) { return R(d, "aileron, %"); }, null);
            A("elevator", "엘리베이터", "%", "0", delegate (HudData d) { return R(d, "elevator, %"); }, null);
            A("rudder", "러더", "%", "0", delegate (HudData d) { return R(d, "rudder, %"); }, null);
            A("rpm", "RPM", "", "0", delegate (HudData d) { return R(d, "RPM 1"); }, null);
            A("power", "출력", "마력", "0", delegate (HudData d) { return Sum(d, "power ", ", hp"); }, null);
            A("thrust", "추력", "kgf", "0", delegate (HudData d) { return Sum(d, "thrust ", ", kgs"); }, null);
            A("efficiency", "프로펠러 효율", "%", "0", delegate (HudData d) { return R(d, "efficiency 1, %"); }, null);
            A("prop_pitch", "프로펠러 피치", "°", "0.0", delegate (HudData d) { return R(d, "pitch 1, deg"); }, null);
            A("manifold", "흡기 압력", "atm", "0.00", delegate (HudData d) { return R(d, "manifold pressure 1, atm"); }, null);
            A("head_temp", "엔진 온도", "°C", "0", delegate (HudData d) { return R(d, "head temp 1, C"); }, null);
            A("oil_temp", "오일 온도", "°C", "0", delegate (HudData d) { return R(d, "oil temp 1, C"); }, null);
            A("water_temp", "냉각수 온도", "°C", "0", delegate (HudData d) { return R(d, "water temp 1, C"); }, null);
            A("mixture", "혼합비", "%", "0", delegate (HudData d) { return R(d, "mixture 1, %"); }, null);
            A("radiator", "라디에이터", "%", "0", delegate (HudData d) { return R(d, "radiator 1, %"); }, null);
            A("fuel_kg", "연료", "kg", "0", delegate (HudData d) { return d.Fuel; }, null);
            A("fuel_pct", "연료", "%", "0", delegate (HudData d) { double f0 = App.FuelStart > 0 ? App.FuelStart : R(d, "Mfuel0, kg"); return f0 > 0 ? d.Fuel / f0 * 100 : double.NaN; }, null);   // 기준 = 출격할 때 실은 연료 (= 100%)
            T("fuel_time", "연료 남은시간(현재속도)", delegate (HudData d) { return d.FuelTime; });
            A("range", "갈 수 있는 거리", "km", "0", delegate (HudData d) { return d.RangeKm; }, null);
            T("ab_time", "연료 남은시간(애프터버너)", delegate (HudData d) { return d.AbTime; });
            A("enemy_near", "가장 가까운 적", "km", "0.0", delegate (HudData d) { return d.Enemies.Count > 0 ? d.Enemies[0].Value : double.NaN; }, null);
            A("home_km", "아군 비행장까지", "km", "0", delegate (HudData d) { return d.HomeKm; }, "homebar");
            T("home_eta", "비행장 도착까지", delegate (HudData d) { return HomeBarItem.EtaSec(d); });
            A("home_margin", "연료 여유 거리", "km", "+0;-0;0", delegate (HudData d) { return d.RangeKm - d.HomeKm; }, null);
            byId["home_margin"].Graphic = "homebar";
            A("ar_base", "비행장 하늘 표시 (AR)", "km", "0", delegate (HudData d) { return d.HomeKm; }, "arF0");
            A("ring", "적기 방향 링", "", "", delegate (HudData d) { return double.NaN; }, "ring");
            byId["ring"].TextOk = false;
        }
    }

    class IndCfg
    {
        public bool Text, Alert, Above = true;
        public double Limit = double.NaN;
    }

    // 오른쪽 아래 글자 항목 목록 (체크한 항목을 한 줄씩)
    // 글자 상자: 그룹(1~4)마다 하나씩, 따로 옮길 수 있음
    class TextItem : HudItem
    {
        readonly int grp;
        public TextItem(App a, int g) : base(a, Settings.TextKey(g), "글자 그룹 " + g) { grp = g; }
        const float BaseW = 340;
        static float Step { get { return 32 * Painter.TextMul; } }

        List<IndDef> Rows() { return app.TextRows(grp); }

        public override bool HasContent { get { return Rows().Count > 0; } }
        protected override SizeF BaseSize { get { return new SizeF(BaseW * Painter.TextMul, Math.Max(1, Rows().Count) * Step); } }

        protected override void Draw(Painter p, Graphics g, HudData d)
        {
            List<IndDef> rows = Rows();
            float w = BaseW * Painter.TextMul;
            for (int i = 0; i < rows.Count; i++)
            {
                IndDef x = rows[i];
                float x0 = 0, y = Step / 2 + i * Step;
                Color? ac = app.AlertColor(x.Id, x.Get(d));
                Painter q = ac.HasValue ? new Painter(g, ac.Value) : p;
                q.Text(x.Name, 16, x0 + 2, y, StringAlignment.Near);
                q.Text(x.Format(d), 20, x0 + w - 2, y, StringAlignment.Far);
                if (ac.HasValue) q.Dispose();
            }
        }
    }

    // ---------------- 설정 ----------------
    class ItemCfg
    {
        public int X = int.MinValue, Y = int.MinValue;
        public bool Visible = true;
        public float Scale = 1f;
        public float SX = 1f, SY = 1f;   // 편집 모드에서 변을 잡아 늘인 비율 (눈금 길이)
        public Color? Col;
        public bool Vertical;   // 게이지 막대 방향 (false = 가로, true = 세로)
        public readonly HashSet<string> HiddenRows = new HashSet<string>();
    }

    class Settings
    {
        public Color Color = Color.FromArgb(60, 255, 110);
        public float Scale = 1f;
        public Keys Hotkey = Keys.F8;
        public bool HideWhenNotFocused = true, ShowWindowOnStart = true;   // 켜 두어도 옆 모니터를 보느라 게임이 안 가려졌으면 계속 보임 (GameUncovered). 화면 읽기는 게임이 앞에 있을 때만
        public int Backdrop = 80; // 항목 뒤 배경 진하기 (0 = 없음)
        public int Opacity = 100; // HUD 전체 불투명도 % (100 = 그대로, 낮을수록 투명)
        public Color? BackColor; // 배경 색 (비우면 글자 색에 맞춰 검정/흰색)
        public string FontName = "Malgun Gothic";
        public float TextScale = 1f;
        public Keys AoaLimKey = Keys.None;     // 게임의 받음각 제한 켜기/끄기 키 (같은 키를 누를 때마다 HUD 표시가 바뀜)
        public bool AoaLimStartOn = false;     // 출격할 때 받음각 제한 상태
        public Keys FlapsKey = Keys.None, AirbrakeKey = Keys.None;
        public bool StateAlertsDone;   // 플랩·에어브레이크·받음각 제한 경고를 처음 한 번 켜 두었는지   // 정하면 게임 값 대신 키 누름으로 상태를 따라감
        public const int TextGroups = 4;
        public readonly List<string> TextOrder = new List<string>();            // 글자 줄 순서 (항목 아이디)
        public readonly Dictionary<string, int> TextGroup = new Dictionary<string, int>(); // 항목 → 글자 그룹 (없으면 1)
        public int GroupOf(string id) { int g; return TextGroup.TryGetValue(id, out g) && g >= 1 && g <= TextGroups ? g : 1; }
        public static string TextKey(int g) { return g <= 1 ? "text" : "text" + g; }
        // 적기 링 기본값 = 사용자가 2026-12-11에 맞춘 크기·위치 (지름 791 px, 모니터 가운데에서 왼쪽 2, 아래 225)
        public const int DefRingDiameter = 791, DefRingDX = -2, DefRingDY = 225;
        public int RingDiameter = DefRingDiameter;
        public bool RwrMissile = true;                    // RWR 화면을 읽어 미사일 방향 표시
        public bool RwrPlanes = false;                     // RWR에 뜬 적기 방향 표시
        public bool RwrMirror = true;                      // 게임 RWR 화면을 링 가운데에 그대로 보여 주기
        public int RwrMirrorAlpha = 90;                    // 불투명도 %
        public double RwrMirrorScale = 1.0;                // 크기 배율 (1 = 게임과 같은 크기)
        public bool MapEnemies = false;                   // 미니맵(게임 지도 정보)의 적기 표시 (거리 포함)
        public bool RadarTrack = true;                    // TWS 레이더 화면을 읽어 표적 추적
        public bool HideOnMap = true;
        public int LayoutW, LayoutH;   // 항목 위치를 저장할 때의 화면 크기 (0 = 예전 설정 → 2560x1440 으로 봄)
        public bool EditGrid = true, GridSnap = true;   // 편집 모드: 격자 보기 / 끌 때 격자에 붙이기
        public int ResMode;            // HUD 크기 맞춤: 0 = 자동(화면 높이에 비례), 1 = 끔(1440p 크기 그대로), 2 = 직접 배율
        public float ResScale = 1f;    // ResMode 2 일 때 배율
        public int GridPx = 40;                          // 격자 칸 (px)
        public bool DebugLog = true;                      // 점검용 기록 (hud_debug.log)                     // M(지도)·Tab(점수판) 동안 HUD 숨기기
        public double GOnset = 6.0;     // 이 G 넘으면 블랙아웃 게이지가 쌓임
        public double GFullSec = 5.0;   // (시작 G + 3G) 로 계속 당기면 0→100% 걸리는 초
        public double GRecover = 15;    // G 를 풀면 1초에 빠지는 %
        public double RadarRangeKm = 74;                  // 레이더 화면 맨 위 거리
        public double RadarHoldSec = 30;                  // 레이더에서 사라진 뒤 계속 보여 줄 시간
        public int RadarX = 2009, RadarY = 672, RadarW = 415, RadarH = 404; // 레이더 화면 안쪽 (3인칭, 2560x1440)
        public int RwrX = 45, RwrY = 540, RwrSize = 440;  // RWR 읽을 영역 (3인칭 시점, 2560x1440 기준)
        public int RingDX = DefRingDX, RingDY = DefRingDY; // 링 가운데 = 모니터 가운데에서 이만큼
        public readonly Dictionary<string, IndCfg> Inds = new Dictionary<string, IndCfg>();
        public bool HasInd; // 설정 파일에 항목 설정(ind.)이 있었는지
        public double NearKm = 5, FarKm = 15, RingMaxKm = 40;
        public double OvsWarnKmh = 170, OvsCritKmh = 100;   // 과속 경고: 부서지는 속도보다 이만큼 낮을 때부터 빨강 / 빠른 깜빡임
        public double NotchKm = 40;   // 이 거리 안에 적이 있을 때만 노치 표시
        public float CamFov = 80;     // 게임 화면 가로 시야각(도). 노치 [ ] 를 하늘 속 자리에 찍을 때 씀
        public float TwsZoom = 3;     // TWS 확대 배율
        public bool FreeLookFollow = true; public float FreeLookSens = 9;   // 자유시점 따라가기, 감도(마우스 100칸당 도)
        public bool RingRadarMarks = true, RingFoeBases = true, TwsBoldWhite = true;
        public bool MiniBases = true;
        public bool RingHomes = true, ArHomes = true, ArFoes = true;   // 링의 아군 기지 / 하늘 표시 아군 / 하늘 표시 적   // 링의 레이더 표적 / 적 기지 / 확대 화면 흰색 진하게
        public float TwsOpacity = 100; // TWS 확대 화면 불투명도 % (낮을수록 투명)
        // 레이더 화면 좌우 끝 각도: 기체마다 (ini radar_span.<기체>=100). 없으면 유로파이터 100, 그 밖 70
        public readonly Dictionary<string, float> RadarSpan = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        public float SpanFor(string vt)
        {
            float x;
            if (!string.IsNullOrEmpty(vt) && RadarSpan.TryGetValue(vt, out x)) return x;
            if (!string.IsNullOrEmpty(vt) && vt.StartsWith("ef_2000", StringComparison.OrdinalIgnoreCase)) return 100;
            return 70;
        }
        public float Outline = 1f; // 테두리 굵기 배율
        public readonly Dictionary<string, double> AbRates = new Dictionary<string, double>();
        // 기체별 플랩 단계 종류 (App.FlapSets 번호). 없으면 0 = 접힘·전투·이륙·착륙
        public readonly Dictionary<string, int> FlapModes = new Dictionary<string, int>();
        // 기체별 블랙아웃 게이지 채우는 시간 (기절한 순간으로 자동으로 맞춤). 없으면 GFullSec
        public readonly Dictionary<string, double> GFullBy = new Dictionary<string, double>();
        public double GFullFor(string vt) { double v; return !string.IsNullOrEmpty(vt) && GFullBy.TryGetValue(vt, out v) ? v : GFullSec; }
        // 기체별 블랙아웃이 쌓이기 시작하는 G (기절한 기록으로 자동으로 맞춤). 없으면 GOnset
        public readonly Dictionary<string, double> GOnBy = new Dictionary<string, double>();
        public double GOnFor(string vt) { double v; return !string.IsNullOrEmpty(vt) && GOnBy.TryGetValue(vt, out v) ? v : GOnset; }
        readonly Dictionary<string, ItemCfg> items = new Dictionary<string, ItemCfg>();
        public Dictionary<string, ItemCfg> Items { get { return items; } }

        static string FilePath { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WT_HUD.ini"); } }
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        bool HasAnyInd()
        {
            foreach (IndCfg c in Inds.Values) if (c.Text || c.Alert || !double.IsNaN(c.Limit)) return true;
            return false;
        }

        public IndCfg Ind(string id)
        {
            IndCfg c;
            if (!Inds.TryGetValue(id, out c)) { c = new IndCfg(); Inds[id] = c; }
            return c;
        }

        public bool HasItem(string k) { ItemCfg c; return items.TryGetValue(k, out c) && c.X != int.MinValue; }

        public ItemCfg Item(string k)
        {
            // 설정 파일을 읽을 때 키를 소문자로 바꾸므로 찾을 때도 소문자로 (arF0 처럼 대문자가 섞인 항목은 껐다 켠 게 다시 켜질 때 저장값을 못 찾던 문제)
            k = k.ToLowerInvariant();
            ItemCfg c;
            if (!items.TryGetValue(k, out c)) { c = new ItemCfg(); items[k] = c; }
            return c;
        }

        public static bool TryColor(string v, out Color c)
        {
            c = Color.Empty;
            v = v.Trim().TrimStart('#');
            int x;
            if (v.Length != 6 || !int.TryParse(v, NumberStyles.HexNumber, Inv, out x)) return false;
            c = Color.FromArgb((x >> 16) & 255, (x >> 8) & 255, x & 255);
            return true;
        }

        public static string Hex(Color c) { return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B); }

        static float Clamp(float f) { return Math.Max(0.5f, Math.Min(3f, f)); }

        public static Settings Load()
        {
            Settings s = new Settings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                foreach (string raw in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                    int eq = line.IndexOf('=');
                    if (eq < 0) continue;
                    string k = line.Substring(0, eq).Trim().ToLowerInvariant(), v = line.Substring(eq + 1).Trim();
                    Color c; float f; Keys key;
                    if (k == "color") { if (TryColor(v, out c)) s.Color = c; }
                    else if (k == "scale") { if (float.TryParse(v, NumberStyles.Float, Inv, out f)) s.Scale = Clamp(f); }
                    else if (k == "aoa_lim_key") { Keys ak; if (Enum.TryParse(v, true, out ak)) s.AoaLimKey = ak; }
                    else if (k == "aoa_lim_start") s.AoaLimStartOn = v == "1";
                    else if (k == "state_alerts") s.StateAlertsDone = v == "1";
                    else if (k == "flaps_key") { Keys fk; if (Enum.TryParse(v, true, out fk)) s.FlapsKey = fk; }
                    else if (k == "airbrake_key") { Keys bk; if (Enum.TryParse(v, true, out bk)) s.AirbrakeKey = bk; }
                    else if (k == "hotkey") { if (Enum.TryParse(v, true, out key)) s.Hotkey = key; }
                    else if (k == "hide_when_not_focused") s.HideWhenNotFocused = v != "0";
                    else if (k == "show_window") s.ShowWindowOnStart = v != "0";
                    else if (k == "back_color") { Color bc; if (TryColor(v, out bc)) s.BackColor = bc; }
                    else if (k == "font") { if (v.Length > 0) s.FontName = v; }
                    else if (k == "text_order") { s.TextOrder.Clear(); foreach (string id in v.Split(new char[] { (char)44 }, StringSplitOptions.RemoveEmptyEntries)) s.TextOrder.Add(id.Trim()); }
                    else if (k.StartsWith("text_group.")) { int g; if (int.TryParse(v, out g) && g >= 1 && g <= TextGroups) s.TextGroup[k.Substring(11)] = g; }
                    else if (k == "text_scale") { float ts; if (float.TryParse(v, NumberStyles.Float, Inv, out ts)) s.TextScale = Math.Max(0.6f, Math.Min(2.5f, ts)); }
                    else if (k == "ring_diameter") { int x; if (int.TryParse(v, out x)) s.RingDiameter = Math.Max(80, Math.Min(1200, x)); }
                    else if (k == "rwr_missile") s.RwrMissile = v != "0";
                    else if (k == "rwr_planes") s.RwrPlanes = v != "0";
                    else if (k == "rwr_mirror") s.RwrMirror = v != "0";
                    else if (k == "rwr_mirror_alpha") { int ia; if (int.TryParse(v, out ia)) s.RwrMirrorAlpha = Math.Max(20, Math.Min(100, ia)); }
                    else if (k == "rwr_mirror_scale") { double dv; if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out dv)) s.RwrMirrorScale = Math.Max(0.5, Math.Min(2.5, dv)); }
                    else if (k == "map_enemies") s.MapEnemies = v != "0";
                    else if (k == "radar_track") s.RadarTrack = v != "0";
                    else if (k == "hide_on_map") s.HideOnMap = v != "0";
                    else if (k == "debug_log") s.DebugLog = v != "0";
                    else if (k == "g_onset") { double x; if (double.TryParse(v, NumberStyles.Float, Inv, out x) && x > 1) s.GOnset = x; }
                else if (k == "g_full_s") { double x; if (double.TryParse(v, NumberStyles.Float, Inv, out x) && x > 0.2) s.GFullSec = x; }
                else if (k == "g_recover") { double x; if (double.TryParse(v, NumberStyles.Float, Inv, out x) && x > 0) s.GRecover = x; }
                else if (k == "radar_range_km") { double x; if (double.TryParse(v, NumberStyles.Float, Inv, out x) && x > 1) s.RadarRangeKm = x; }
                    else if (k == "radar_hold_s") { double x; if (double.TryParse(v, NumberStyles.Float, Inv, out x) && x >= 5) s.RadarHoldSec = x; }
                    else if (k == "radar_area")
                    {
                        string[] ra = v.Split(',');
                        int a1, a2, a3, a4;
                        if (ra.Length == 4 && int.TryParse(ra[0], out a1) && int.TryParse(ra[1], out a2) && int.TryParse(ra[2], out a3) && int.TryParse(ra[3], out a4) && a3 > 50 && a4 > 50)
                        { s.RadarX = a1; s.RadarY = a2; s.RadarW = a3; s.RadarH = a4; }
                    }
                    else if (k == "rwr_area")
                    {
                        string[] ra = v.Split(',');
                        int a1, a2, a3;
                        if (ra.Length == 3 && int.TryParse(ra[0].Trim(), out a1) && int.TryParse(ra[1].Trim(), out a2) && int.TryParse(ra[2].Trim(), out a3) && a3 >= 100)
                        { s.RwrX = a1; s.RwrY = a2; s.RwrSize = a3; }
                    }
                    else if (k == "ring_center")
                    {
                        string[] rc = v.Split(',');
                        int rx, ry;
                        if (rc.Length == 2 && int.TryParse(rc[0].Trim(), out rx) && int.TryParse(rc[1].Trim(), out ry)) { s.RingDX = rx; s.RingDY = ry; }
                    }
                    else if (k == "near_km") { double x; if (double.TryParse(v, NumberStyles.Float, Inv, out x)) s.NearKm = x; }
                    else if (k == "far_km") { double x; if (double.TryParse(v, NumberStyles.Float, Inv, out x)) s.FarKm = x; }
                    else if (k == "notch_km") { double x; if (double.TryParse(v, NumberStyles.Float, Inv, out x)) s.NotchKm = x; }
                    else if (k.StartsWith("radar_span.")) { float x; if (float.TryParse(v, NumberStyles.Float, Inv, out x) && x >= 10 && x <= 180) s.RadarSpan[k.Substring(11)] = x; }
                    else if (k == "ovs_warn_kmh") { double x; if (double.TryParse(v, NumberStyles.Float, Inv, out x) && x >= 0 && x <= 800) s.OvsWarnKmh = x; }
                    else if (k == "ovs_crit_kmh") { double x; if (double.TryParse(v, NumberStyles.Float, Inv, out x) && x >= 0 && x <= 800) s.OvsCritKmh = x; }
                    else if (k == "tws_opacity") { float x; if (float.TryParse(v, NumberStyles.Float, Inv, out x) && x >= 10 && x <= 100) s.TwsOpacity = x; }
                    else if (k == "ring_radar_marks") s.RingRadarMarks = v != "0";
                    else if (k == "ring_foe_bases") s.RingFoeBases = v != "0";
                    else if (k == "ring_homes") s.RingHomes = v != "0";
                    else if (k == "mini_bases") s.MiniBases = v != "0";
                    else if (k == "edit_grid") s.EditGrid = v != "0";
                    else if (k == "layout_res") { string[] lr = v.Split('x'); int lw, lh; if (lr.Length == 2 && int.TryParse(lr[0], out lw) && int.TryParse(lr[1], out lh) && lw > 200 && lh > 200) { s.LayoutW = lw; s.LayoutH = lh; } }
                    else if (k == "grid_snap") s.GridSnap = v != "0";
                    else if (k == "res_mode") { int rm; if (int.TryParse(v, NumberStyles.Integer, Inv, out rm)) s.ResMode = Math.Max(0, Math.Min(2, rm)); }
                    else if (k == "res_scale") { float rs; if (float.TryParse(v, NumberStyles.Float, Inv, out rs)) s.ResScale = Math.Max(0.3f, Math.Min(2f, rs)); }
                    else if (k == "grid_px") { int gp; if (int.TryParse(v, NumberStyles.Integer, Inv, out gp)) s.GridPx = Math.Max(5, Math.Min(200, gp)); }
                    else if (k == "ar_homes") s.ArHomes = v != "0";
                    else if (k == "ar_foes") s.ArFoes = v != "0";
                    else if (k == "tws_bold_white") s.TwsBoldWhite = v != "0";
            else if (k == "free_look_follow") s.FreeLookFollow = v != "0";
            else if (k == "free_look_sens") { float x; if (float.TryParse(v, NumberStyles.Float, Inv, out x) && x > 0 && x <= 100) s.FreeLookSens = x; }
                    else if (k == "tws_zoom") { float x; if (float.TryParse(v, NumberStyles.Float, Inv, out x) && x >= 1 && x <= 10) s.TwsZoom = x; }
                    else if (k == "cam_fov") { float x; if (float.TryParse(v, NumberStyles.Float, Inv, out x) && x > 20 && x < 150) s.CamFov = x; }
                    else if (k == "ring_max_km") { double x; if (double.TryParse(v, NumberStyles.Float, Inv, out x)) s.RingMaxKm = x; }
                    else if (k == "outline") { float ol; if (float.TryParse(v, NumberStyles.Float, Inv, out ol)) s.Outline = Math.Max(0f, Math.Min(3f, ol)); }
                    else if (k == "opacity") { int op; if (int.TryParse(v, out op)) s.Opacity = Math.Max(20, Math.Min(100, op)); }
                    else if (k == "backdrop") { int bd; if (int.TryParse(v, out bd)) s.Backdrop = Math.Max(0, Math.Min(220, bd)); }
                    else if (k.StartsWith("ind."))
                    {
                        // ind.이름=글자(1/0),경고(1/0),조건(>=, <=),기준값
                        s.HasInd = true;
                        string[] p = v.Split(',');
                        IndCfg ic = new IndCfg();
                        ic.Text = p.Length > 0 && p[0].Trim() == "1";
                        ic.Alert = p.Length > 1 && p[1].Trim() == "1";
                        ic.Above = !(p.Length > 2 && p[2].Trim() == "<=");
                        double lim;
                        if (p.Length > 3 && double.TryParse(p[3].Trim(), NumberStyles.Float, Inv, out lim)) ic.Limit = lim;
                        s.Inds[k.Substring(4)] = ic;
                    }
                    else if (k.StartsWith("g_on."))
                    {
                        double gv;
                        if (double.TryParse(v, NumberStyles.Float, Inv, out gv) && gv >= 3 && gv <= 12) s.GOnBy[line.Substring(5, eq - 5).Trim()] = gv;
                    }
                    else if (k.StartsWith("g_full."))
                    {
                        double gv;
                        if (double.TryParse(v, NumberStyles.Float, Inv, out gv) && gv >= 0.5 && gv <= 60) s.GFullBy[line.Substring(7, eq - 7).Trim()] = gv;
                    }
                    else if (k.StartsWith("flap_mode."))
                    {
                        int fm;
                        if (int.TryParse(v, out fm) && fm >= 0 && fm <= 3) s.FlapModes[line.Substring(10, eq - 10).Trim()] = fm;
                    }
                    else if (k.StartsWith("ab_rate."))
                    {
                        double r;
                        if (double.TryParse(v, NumberStyles.Float, Inv, out r) && r > 0) s.AbRates[line.Substring(8, eq - 8).Trim()] = r;
                    }
                    else if (k.StartsWith("item."))
                    {
                        ItemCfg ic = s.Item(k.Substring(5));
                        string[] p = v.Split(',');
                        int n;
                        if (p.Length > 0 && int.TryParse(p[0], NumberStyles.Integer, Inv, out n)) ic.X = n;
                        if (p.Length > 1 && int.TryParse(p[1], NumberStyles.Integer, Inv, out n)) ic.Y = n;
                        if (p.Length > 2) ic.Visible = p[2].Trim() != "0";
                        if (p.Length > 3 && float.TryParse(p[3], NumberStyles.Float, Inv, out f)) ic.Scale = Clamp(f);
                        if (p.Length > 4 && TryColor(p[4], out c)) ic.Col = c;
                        if (p.Length > 5)
                            foreach (string r in p[5].Split('/'))
                                if (r.Trim().Length > 0) ic.HiddenRows.Add(r.Trim());
                        if (p.Length > 6 && float.TryParse(p[6], NumberStyles.Float, Inv, out f) && f > 0) ic.SX = Math.Max(0.5f, Math.Min(4f, f));
                        if (p.Length > 7 && float.TryParse(p[7], NumberStyles.Float, Inv, out f) && f > 0) ic.SY = Math.Max(0.5f, Math.Min(4f, f));
                        if (p.Length > 8) ic.Vertical = p[8].Trim() == "1";
                    }
                }
            }
            catch (Exception ex) { Program.Log(ex); }
            return s;
        }

        public void Save()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# WT HUD 설정 - 프로그램 메뉴에서 바꾸면 자동으로 저장됩니다.");
                sb.AppendLine("# item.이름=X,Y,보이기(1/0),크기,색(비우면 전체 색),숨긴 줄(/로 구분)");
                sb.AppendLine("show_window=" + (ShowWindowOnStart ? "1" : "0"));
                sb.AppendLine("backdrop=" + Backdrop);
                sb.AppendLine("opacity=" + Opacity);
                sb.AppendLine("outline=" + Outline.ToString(Inv));
                sb.AppendLine("back_color=" + (BackColor.HasValue ? Hex(BackColor.Value) : ""));
                sb.AppendLine("font=" + FontName);
                sb.AppendLine("text_scale=" + TextScale.ToString(Inv));
                sb.AppendLine("# 글자 줄 순서, 항목별 글자 그룹(1~4)");
                sb.AppendLine("text_order=" + string.Join(",", TextOrder.ToArray()));
                foreach (KeyValuePair<string, int> kv in TextGroup) if (kv.Value != 1) sb.AppendLine("text_group." + kv.Key + "=" + kv.Value);
                sb.AppendLine("# 적기 링 지름(픽셀), 거리 색 기준(km), 링에 보일 최대 거리(km), 속도 경고(km/h, 0 = 끔)");
                sb.AppendLine("ring_diameter=" + RingDiameter);
                sb.AppendLine("# 링 가운데 위치 = 모니터 가운데에서 가로,세로 픽셀");
                sb.AppendLine("ring_center=" + RingDX + "," + RingDY);
                sb.AppendLine("# RWR 화면을 읽어 미사일 방향 표시 (1/0), 읽을 영역 = 왼쪽,위,크기 (RWR 원 중심이 영역 가운데)");
                sb.AppendLine("rwr_missile=" + (RwrMissile ? "1" : "0"));
                sb.AppendLine("rwr_planes=" + (RwrPlanes ? "1" : "0"));
                sb.AppendLine("rwr_mirror=" + (RwrMirror ? "1" : "0"));
                sb.AppendLine("rwr_mirror_alpha=" + RwrMirrorAlpha);
                sb.AppendLine("rwr_mirror_scale=" + RwrMirrorScale.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("map_enemies=" + (MapEnemies ? "1" : "0"));
                sb.AppendLine("radar_track=" + (RadarTrack ? "1" : "0"));
                sb.AppendLine("hide_on_map=" + (HideOnMap ? "1" : "0"));
                sb.AppendLine("debug_log=" + (DebugLog ? "1" : "0"));
                sb.AppendLine("g_onset=" + GOnset.ToString(Inv));
            sb.AppendLine("g_full_s=" + GFullSec.ToString(Inv));
            sb.AppendLine("g_recover=" + GRecover.ToString(Inv));
            sb.AppendLine("radar_range_km=" + RadarRangeKm.ToString(Inv));
                sb.AppendLine("radar_hold_s=" + RadarHoldSec.ToString(Inv));
                sb.AppendLine("radar_area=" + RadarX + "," + RadarY + "," + RadarW + "," + RadarH);
                sb.AppendLine("rwr_area=" + RwrX + "," + RwrY + "," + RwrSize);
                sb.AppendLine("near_km=" + NearKm.ToString(Inv));
                sb.AppendLine("far_km=" + FarKm.ToString(Inv));
                sb.AppendLine("ring_max_km=" + RingMaxKm.ToString(Inv));
                sb.AppendLine("notch_km=" + NotchKm.ToString(Inv));
                sb.AppendLine("cam_fov=" + CamFov.ToString(Inv));
                sb.AppendLine("tws_zoom=" + TwsZoom.ToString(Inv));
                sb.AppendLine("ring_radar_marks=" + (RingRadarMarks ? 1 : 0));
                sb.AppendLine("ring_foe_bases=" + (RingFoeBases ? 1 : 0));
                sb.AppendLine("ring_homes=" + (RingHomes ? 1 : 0));
                sb.AppendLine("mini_bases=" + (MiniBases ? 1 : 0));
                sb.AppendLine("# layout_res = 항목 위치를 저장한 화면 해상도 (다른 해상도에서 켜면 위치를 비율로 옮김)");
                if (LayoutW > 0) sb.AppendLine("layout_res=" + LayoutW + "x" + LayoutH);
                sb.AppendLine("edit_grid=" + (EditGrid ? 1 : 0));
                sb.AppendLine("grid_snap=" + (GridSnap ? 1 : 0));
                sb.AppendLine("grid_px=" + GridPx);
                sb.AppendLine("# HUD 크기 맞춤: 0 = 자동(화면 높이/1440), 1 = 끔(1440p 크기 그대로), 2 = res_scale 배율");
                sb.AppendLine("res_mode=" + ResMode);
                sb.AppendLine("res_scale=" + ResScale.ToString("0.##", Inv));
                sb.AppendLine("ar_homes=" + (ArHomes ? 1 : 0));
                sb.AppendLine("ar_foes=" + (ArFoes ? 1 : 0));
                sb.AppendLine("tws_bold_white=" + (TwsBoldWhite ? 1 : 0));
            sb.AppendLine("free_look_follow=" + (FreeLookFollow ? 1 : 0));
            sb.AppendLine("free_look_sens=" + FreeLookSens.ToString(Inv));
                sb.AppendLine("tws_opacity=" + TwsOpacity.ToString(Inv));
                sb.AppendLine("ovs_warn_kmh=" + OvsWarnKmh.ToString(Inv));
                sb.AppendLine("ovs_crit_kmh=" + OvsCritKmh.ToString(Inv));
                foreach (KeyValuePair<string, float> kv in RadarSpan) sb.AppendLine("radar_span." + kv.Key.ToLowerInvariant() + "=" + kv.Value.ToString(Inv));
                sb.AppendLine("color=" + Hex(Color));
                sb.AppendLine("scale=" + Scale.ToString(Inv));
                sb.AppendLine("hotkey=" + Hotkey);
                sb.AppendLine("# 받음각 제한 키(게임과 같은 키), 출격할 때 상태(1 = 켜짐)");
                sb.AppendLine("aoa_lim_key=" + AoaLimKey);
                sb.AppendLine("aoa_lim_start=" + (AoaLimStartOn ? 1 : 0));
                sb.AppendLine("# 플랩·에어브레이크 키 (None = 게임 값 그대로 씀)");
                sb.AppendLine("flaps_key=" + FlapsKey);
                sb.AppendLine("airbrake_key=" + AirbrakeKey);
                sb.AppendLine("state_alerts=" + (StateAlertsDone ? 1 : 0));
                sb.AppendLine("hide_when_not_focused=" + (HideWhenNotFocused ? "1" : "0"));
                foreach (KeyValuePair<string, ItemCfg> kv in items)
                {
                    ItemCfg c = kv.Value;
                    sb.AppendLine(string.Format(Inv, "item.{0}={1},{2},{3},{4},{5},{6},{7},{8},{9}", kv.Key,
                        c.X == int.MinValue ? "" : c.X.ToString(Inv), c.Y == int.MinValue ? "" : c.Y.ToString(Inv),
                        c.Visible ? 1 : 0, c.Scale, c.Col.HasValue ? Hex(c.Col.Value) : "", string.Join("/", c.HiddenRows), c.SX, c.SY, c.Vertical ? 1 : 0));
                }
                sb.AppendLine("# ind.항목=글자에 보이기(1/0),경고(1/0),조건(>= 이상 / <= 이하),기준값");
                foreach (KeyValuePair<string, IndCfg> kv in Inds)
                {
                    IndCfg c = kv.Value;
                    if (!c.Text && !c.Alert && double.IsNaN(c.Limit)) continue;
                    sb.AppendLine("ind." + kv.Key + "=" + (c.Text ? "1" : "0") + "," + (c.Alert ? "1" : "0") + "," + (c.Above ? ">=" : "<=") + "," + (double.IsNaN(c.Limit) ? "" : c.Limit.ToString("0.###", Inv)));
                }
                if (Inds.Count == 0 || !HasAnyInd()) sb.AppendLine("ind.none=0,0,>=,");
                sb.AppendLine("# 기체별 애프터버너 연료 소모량 (kg/초, 애프터버너를 켜고 날 때 자동으로 잼)");
                foreach (KeyValuePair<string, double> kv in AbRates)
                    sb.AppendLine("ab_rate." + kv.Key + "=" + kv.Value.ToString("0.###", Inv));
                sb.AppendLine("# 기체별 플랩 단계 (0 = 접힘·전투·이륙·착륙, 1 = 접힘·전투·이륙, 2 = 접힘·이륙·착륙, 3 = 접힘·이륙)");
                foreach (KeyValuePair<string, int> kv in FlapModes)
                    sb.AppendLine("flap_mode." + kv.Key + "=" + kv.Value);
                sb.AppendLine("# 기체별 블랙아웃 게이지 채우는 시간(초), 기절한 순간으로 자동으로 맞춤");
                foreach (KeyValuePair<string, double> kv in GFullBy)
                    sb.AppendLine("g_full." + kv.Key + "=" + kv.Value.ToString("0.##", Inv));
                sb.AppendLine("# 기체별 블랙아웃이 쌓이기 시작하는 G, 기절한 기록으로 자동으로 맞춤");
                foreach (KeyValuePair<string, double> kv in GOnBy)
                    sb.AppendLine("g_on." + kv.Key + "=" + kv.Value.ToString("0.##", Inv));
                File.WriteAllText(FilePath, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex) { Program.Log(ex); }
        }
    }

    class HotkeyWindow : NativeWindow
    {
        readonly Action cb;
        public HotkeyWindow(Action cb) { this.cb = cb; CreateHandle(new CreateParams()); }
        public bool Register(Keys k) { return N.RegisterHotKey(Handle, 1, 0x4000, (uint)k); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312) { cb(); return; }
            base.WndProc(ref m);
        }
    }

    // 편집 모드 격자: 화면 전체에 까는 클릭 통과 창 (항목들 밑). 화면 가운데를 기준으로 칸을 나눔
    class GridOverlay : Form
    {
        public GridOverlay()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
            TopMost = true; Text = "WT HUD - 격자"; Bounds = Screen.PrimaryScreen.Bounds;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x08000000; return cp; }   // 레이어드 · 클릭 통과 · 툴창 · 포커스 안 뺏음
        }
        public void Draw(int step)
        {
            Rectangle b = Screen.PrimaryScreen.Bounds;
            Bounds = b;
            int W = b.Width, H = b.Height, cx = W / 2, cy = H / 2;
            step = Math.Max(5, step);
            using (Bitmap bmp = new Bitmap(W, H))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    using (Pen thin = new Pen(Color.FromArgb(40, 255, 255, 255), 1f))
                    using (Pen thick = new Pen(Color.FromArgb(95, 255, 255, 255), 1f))
                    using (Pen mid = new Pen(Color.FromArgb(160, 255, 210, 60), 1.5f))
                    using (Pen half = new Pen(Color.FromArgb(38, 255, 255, 255), 1f))
                    {
                        // 칸 사이 가운데에 점선 한 줄씩 (붙기는 실선 칸에만)
                        half.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
                        float hs = step / 2f;
                        for (int k = -(cx / step) - 1; cx + k * step + hs < W; k++) { float x = cx + k * step + hs; if (x >= 0) g.DrawLine(half, x, 0, x, H); }
                        for (int k = -(cy / step) - 1; cy + k * step + hs < H; k++) { float y = cy + k * step + hs; if (y >= 0) g.DrawLine(half, 0, y, W, y); }
                        for (int k = -(cx / step); cx + k * step < W; k++) { int x = cx + k * step; if (x >= 0) g.DrawLine(k % 5 == 0 ? thick : thin, x, 0, x, H); }
                        for (int k = -(cy / step); cy + k * step < H; k++) { int y = cy + k * step; if (y >= 0) g.DrawLine(k % 5 == 0 ? thick : thin, 0, y, W, y); }
                        g.DrawLine(mid, cx, 0, cx, H); g.DrawLine(mid, 0, cy, W, cy);
                    }
                }
                IntPtr scr = N.GetDC(IntPtr.Zero), mem = N.CreateCompatibleDC(scr), hb = IntPtr.Zero, old = IntPtr.Zero;
                try
                {
                    hb = bmp.GetHbitmap(Color.FromArgb(0));
                    old = N.SelectObject(mem, hb);
                    N.SIZE sz = new N.SIZE(); sz.cx = W; sz.cy = H;
                    N.POINT src = new N.POINT();
                    N.BLENDFUNCTION bf = new N.BLENDFUNCTION();
                    bf.BlendOp = 0; bf.BlendFlags = 0; bf.SourceConstantAlpha = 255; bf.AlphaFormat = 1;
                    N.UpdateLayeredWindow(Handle, scr, IntPtr.Zero, ref sz, mem, ref src, 0, ref bf, 2);
                }
                finally
                {
                    if (old != IntPtr.Zero) N.SelectObject(mem, old);
                    if (hb != IntPtr.Zero) N.DeleteObject(hb);
                    N.DeleteDC(mem);
                    N.ReleaseDC(IntPtr.Zero, scr);
                }
            }
        }
    }

    // ---------------- 프로그램 본체 ----------------
    class App : ApplicationContext
    {
        public readonly Settings Cfg;
        readonly Telemetry tel = new Telemetry();
        readonly RwrReader rwr = new RwrReader();
        public RwrReader Rwr { get { return rwr; } }
        readonly List<HudItem> items = new List<HudItem>();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly HotkeyWindow hk;
        public double CamYaw, CamPitch;   // 카메라가 기수에서 돌아간 각도(도): 좌우 = 게임 나침반 시야 부채꼴, 위아래 = 우클릭 중 마우스
        double coneYaw = double.NaN; int coneAt = -100000; double coneConf;
        Bitmap coneBmp;
        void ReadConeNow()
        {
            try
            {
                Rectangle sb = Screen.PrimaryScreen.Bounds;
                float cx, cy, R; ConeReader.Geometry(sb.Width, sb.Height, out cx, out cy, out R);
                int half = (int)Math.Ceiling(R * 0.4f) + 2, sz = half * 2;
                if (coneBmp == null || coneBmp.Width != sz) { if (coneBmp != null) coneBmp.Dispose(); coneBmp = new Bitmap(sz, sz, PixelFormat.Format32bppArgb); }
                int x0 = sb.X + (int)Math.Round(cx) - half, y0 = sb.Y + (int)Math.Round(cy) - half;
                using (Graphics g = Graphics.FromImage(coneBmp)) g.CopyFromScreen(x0, y0, 0, 0, coneBmp.Size);
                double conf, wd; double a = ConeReader.Read(coneBmp, cx - (x0 - sb.X), cy - (y0 - sb.Y), R, out conf, out wd);
                coneConf = conf;
                if (!double.IsNaN(a))
                {
                    int now = Environment.TickCount;
                    if (double.IsNaN(coneYaw) || now - coneAt > 600 || Math.Abs(Wrap180(a - coneYaw)) > 70) coneYaw = a;
                    else coneYaw = Wrap180(coneYaw + Wrap180(a - coneYaw) * 0.5);
                    coneAt = now;
                }
            }
            catch (Exception ex) { Program.Log(ex); }
        }
        public bool FreeLook;
        readonly int ownPid = Process.GetCurrentProcess().Id;
        bool editing, force = true, fgOk = true;
        int tick;
        string lastSig = "";
        ToolStripMenuItem miEdit, miHideFg, miSize;
        ControlForm form;
        public Icon AppIcon;

        public List<HudItem> Items { get { return items; } }
        public bool Editing { get { return editing; } }
        public HudData Current { get { return tel.Get(); } }

        public static readonly string[] PalNames = { "초록", "노랑", "하늘", "흰색", "빨강", "주황" };
        public static readonly Color[] PalColors = {
            Color.FromArgb(60, 255, 110), Color.FromArgb(255, 201, 60), Color.FromArgb(127, 212, 255),
            Color.White, Color.FromArgb(255, 80, 80), Color.FromArgb(255, 150, 40) };

        public static bool Quiet;   // --quiet : 전투 중 교체할 때 설정 창을 띄우지 않음
        public App()
        {
            Cfg = Settings.Load();
            CfgS = Cfg;
            UpdateRes();
            ApplyLook();
            items.Add(new HeadingItem(this));
            items.Add(new SpeedItem(this));
            items.Add(new AltItem(this));
            items.Add(new ClimbItem(this));
            for (int g = 1; g <= Settings.TextGroups; g++) items.Add(new TextItem(this, g));
            items.Add(new RingItem(this));
            items.Add(new OverspeedItem(this));
            items.Add(new GBarItem(this));
            items.Add(new HomeBarItem(this));
            for (int k = 0; k < 4; k++) items.Add(new AirMarkItem(this, k));
            MigrateInds();
            if (!Cfg.StateAlertsDone)
            {
                foreach (string sid in new string[] { "flaps_state", "airbrake_state", "aoa_lim" })
                {
                    IndCfg sc = Cfg.Ind(sid); sc.Alert = true; sc.Above = true; sc.Limit = 1;
                }
                Cfg.StateAlertsDone = true;
                Cfg.Save();
            }
            foreach (HudItem it in items) it.Cfg = Cfg.Item(it.Key);
            MigrateLayout(Cfg.LayoutW > 0 ? Cfg.LayoutW : RefW, Cfg.LayoutH > 0 ? Cfg.LayoutH : RefH);
            foreach (HudItem it in items)
            {
                IntPtr h = it.Handle;
                Place(it);
            }
            BuildTray();
            hk = new HotkeyWindow(ToggleEdit);
            bool hkOk = hk.Register(Cfg.Hotkey);
            tel.LoadAbRates(Cfg.AbRates);
            tel.Start();
            rwr.AreaX = Cfg.RwrX; rwr.AreaY = Cfg.RwrY; rwr.AreaSize = Cfg.RwrSize;
            LoadVne();
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate { try { BeginInvokeUi(OnResChanged); } catch (Exception ex) { Program.Log(ex); } };
            rwr.RX = Cfg.RadarX; rwr.RY = Cfg.RadarY; rwr.RW = Cfg.RadarW; rwr.RH = Cfg.RadarH;
            rwr.Start();
            timer.Interval = 33;
            timer.Tick += OnTick;
            timer.Start();
            N.timeBeginPeriod(1);   // 이 프로그램의 타이머를 1ms 단위로 (링을 100번/초 그리려고). 프로그램이 끝나면 저절로 풀림
            Thread rt = new Thread(RingLoop); rt.IsBackground = true; rt.Priority = ThreadPriority.AboveNormal; rt.Name = "ring"; rt.Start();
            if (!hkOk)
                tray.ShowBalloonTip(5000, "WT HUD", Cfg.Hotkey + " 키를 쓸 수 없어 단축키가 꺼졌습니다.\n설정 창의 편집 모드 버튼을 쓰세요.", ToolTipIcon.Warning);
            if (Cfg.ShowWindowOnStart && !Quiet) ShowControl();
            else tray.ShowBalloonTip(4000, "WT HUD 실행 중", "작업 표시줄 HUD 아이콘 더블클릭 : 설정 창", ToolTipIcon.Info);
            if (StartEdit)   // 점검용 --edit : 켜자마자 편집 모드 (해상도 시험 화면 찍기)
            {
                System.Windows.Forms.Timer et = new System.Windows.Forms.Timer(); et.Interval = 1500;
                et.Tick += delegate { et.Stop(); et.Dispose(); if (!editing) ToggleEdit(); };
                et.Start();
            }
        }
        public static bool StartEdit;

        public IndCfg Ind(string id) { return Cfg.Ind(id); }
        public int TextOrderKey(IndDef x) { int i = Cfg.TextOrder.IndexOf(x.Id); return i >= 0 ? i : 10000 + Inds.All.IndexOf(x); }
        public List<IndDef> TextRows(int g)
        {
            List<IndDef> r = new List<IndDef>();
            foreach (IndDef x in Inds.All) if (x.TextOk && Ind(x.Id).Text && Cfg.GroupOf(x.Id) == g) r.Add(x);
            r.Sort(delegate (IndDef a, IndDef b) { return TextOrderKey(a).CompareTo(TextOrderKey(b)); });
            return r;
        }
        public HudItem FindItem(string key) { foreach (HudItem it in items) if (it.Key == key) return it; return null; }
        HudItem rwrCopy { get { return FindItem("rwrcopy"); } }
        int lastMirrorSeq = -1;

        // 경고: 체크한 항목이 기준을 넘으면 빨간색 (0.4초마다 깜박임). 아니면 null
        public static bool BlinkOn { get { return (Environment.TickCount / 400) % 2 == 0; } }

        // ---- 노치 · 귀환 ----
        public bool NotchActive, HomeKnown, TwsLockOn, TwsCursorOn;
        public string LastVType = "";
        public PointF TwsCursor; public string TwsSrc = "";
        public readonly PointF[] NotchPt = new PointF[2];
        public readonly bool[] NotchOnScreen = new bool[2];
        public readonly double[] NotchArrow = new double[2];

        // 내 기수 기준 방향(도)·고각(도)을 게임 화면 위 점으로. 화면 밖이면 false + 가장자리 점, arrow = 화면에서 그쪽 각도
        public bool ProjectSky(double relAz, double elev, double pitch, out PointF pt, out double arrow)
        {
            Rectangle b = Screen.PrimaryScreen.Bounds;
            float W = b.Width, H = b.Height;
            float ox = b.X + W / 2f, oy = b.Y + H / 2f - 92f * H / 1440f;   // 3인칭 조준점 (화면 가운데보다 조금 위)
            double f = (W / 2.0) / Math.Tan(Cfg.CamFov / 2.0 * Math.PI / 180);
            double a = relAz * Math.PI / 180, e = elev * Math.PI / 180, p = (double.IsNaN(pitch) ? 0 : pitch) * Math.PI / 180;
            double dx = Math.Cos(e) * Math.Sin(a), dy = Math.Cos(e) * Math.Cos(a), dz = Math.Sin(e);
            double vx = dx, vy = -dy * Math.Sin(p) + dz * Math.Cos(p), vz = dy * Math.Cos(p) + dz * Math.Sin(p);
            if (CamYaw != 0 || CamPitch != 0)
            {
                // 자유시점: 카메라가 오른쪽(+)으로 CamYaw, 위(+)로 CamPitch 만큼 돌아간 만큼 반대로 돌림
                double cy = CamYaw * Math.PI / 180, cp = CamPitch * Math.PI / 180;
                double x1 = vx * Math.Cos(cy) - vz * Math.Sin(cy), z1 = vx * Math.Sin(cy) + vz * Math.Cos(cy);
                double y2 = vy * Math.Cos(cp) - z1 * Math.Sin(cp), z2 = vy * Math.Sin(cp) + z1 * Math.Cos(cp);
                vx = x1; vy = y2; vz = z2;
            }
            const float M = 70;
            if (vz > 0.05)
            {
                float sx = (float)(ox + f * vx / vz), sy = (float)(oy - f * vy / vz);
                if (sx > b.Left + M && sx < b.Right - M && sy > b.Top + M && sy < b.Bottom - M)
                {
                    pt = new PointF(sx, sy); arrow = 0; return true;
                }
            }
            double ux = vx, uy = -vy;
            if (vz <= 0.05) { ux = vx >= 0 ? 1 : -1; uy = -vy; }
            double len = Math.Sqrt(ux * ux + uy * uy);
            if (len < 1e-6) { ux = 1; uy = 0; len = 1; }
            ux /= len; uy /= len;
            double tx = Math.Abs(ux) > 1e-6 ? (W / 2 - M) / Math.Abs(ux) : double.MaxValue;
            double ty = Math.Abs(uy) > 1e-6 ? (H / 2 - M) / Math.Abs(uy) : double.MaxValue;
            double t = Math.Min(tx, ty);
            pt = new PointF((float)(b.X + W / 2f + ux * t), (float)(b.Y + H / 2f + uy * t));
            arrow = Math.Atan2(uy, ux);
            return false;
        }

        // 노치 기준 적: 노치 거리 안의 적 중 12시(기수 앞)에 가장 가까운 적
        public static int NotchRef(HudData d, double maxKm) { return NotchRef(d.Enemies, maxKm); }
        public static int NotchRef(List<KeyValuePair<double, double>> en, double maxKm)
        {
            int best = -1; double bestOff = 999;
            for (int i = 0; i < en.Count; i++)
            {
                if (en[i].Value > maxKm) continue;
                double b = en[i].Key; double off = Math.Abs(b > 180 ? b - 360 : b);
                if (off < bestOff) { bestOff = off; best = i; }
            }
            return best;
        }

        List<KeyValuePair<double, double>> notchEn = new List<KeyValuePair<double, double>>();   // 링 표시를 꺼도 남겨 둔 미니맵 적 위치

        static double PitchOf(HudData d)
        {
            double tas = d.Tas / 3.6;
            double gam = (!double.IsNaN(d.Vy) && tas > 1) ? Math.Asin(Math.Max(-1, Math.Min(1, d.Vy / tas))) * 180 / Math.PI : double.NaN;
            return ClimbItem.NosePitch(d, gam);
        }

        List<double> notchMsl = new List<double>();
        int notchSide; double notchAz = double.NaN; int notchSeen = -100000;

        static double Wrap180(double a) { while (a > 180) a -= 360; while (a < -180) a += 360; return a; }

        // 노치: RWR의 MSL 중 12시(기수 앞)에 가장 가까운 것 기준, 그 옆 90° 중 덜 도는 쪽 하나를 수평선에 [ ]
        void UpdateNotch(HudData d, List<double> msl)
        {
            HomeKnown = !double.IsNaN(d.HomeKm);
            UpdateAr(d);
            int now = Environment.TickCount;
            if (d.Valid && msl.Count > 0)
            {
                double best = double.NaN;
                foreach (double m in msl) { double r = Wrap180(m); if (double.IsNaN(best) || Math.Abs(r) < Math.Abs(best)) best = r; }
                double a1 = Wrap180(best - 90), a2 = Wrap180(best + 90);
                int side = Math.Abs(a1) <= Math.Abs(a2) ? -1 : 1;
                // 양쪽이 비슷하면(20° 안) 쪽을 바꾸지 않음 → 왔다 갔다 하지 않게
                if (notchSide != 0 && side != notchSide && Math.Abs(Math.Abs(a1) - Math.Abs(a2)) < 20) side = notchSide;
                double target = side < 0 ? a1 : a2;
                if (notchSide != side || double.IsNaN(notchAz)) notchAz = target;
                else notchAz = Wrap180(notchAz + Wrap180(target - notchAz) * 0.25);
                notchSide = side; notchSeen = now;
            }
            // 미사일이 잠깐 안 보여도 1.5초는 그대로 둠
            NotchActive = d.Valid && !double.IsNaN(notchAz) && now - notchSeen < 1500;
            if (!NotchActive) { if (now - notchSeen >= 1500) { notchSide = 0; notchAz = double.NaN; } return; }
            PointF pt; double ar;
            NotchOnScreen[0] = ProjectSky(notchAz, 0, PitchOf(d), out pt, out ar);
            NotchPt[0] = pt; NotchArrow[0] = ar;
        }

        // ---- 비행장 AR: 땅 위 실제 비행장 자리에 활주로·폭탄 (아군 2곳 · 적 2곳) ----
        public readonly bool[] ArOn = new bool[4], ArScreen = new bool[4], ArFoe = new bool[4], ArMini = new bool[4];
        public readonly PointF[] ArPt = new PointF[4];
        public readonly double[] ArArrow = new double[4], ArKm = new double[4];

        // 흔들림 줄이기: 방향·각도를 천천히 따라가게 (틱마다 ArSmooth 만큼)
        readonly double[] arAz = new double[4], arEl = new double[4];
        readonly bool[] arWas = new bool[4];
        double arPitch = double.NaN;
        const double ArSmooth = 0.12;

        void UpdateAr(HudData d)
        {
            bool[] was = (bool[])ArOn.Clone();
            for (int k = 0; k < 4; k++) ArOn[k] = false;
            if (!d.Valid) { arPitch = double.NaN; return; }
            double rawPitch = PitchOf(d);
            if (double.IsNaN(arPitch) || double.IsNaN(rawPitch)) arPitch = rawPitch; else arPitch += (rawPitch - arPitch) * ArSmooth;
            double pitch = arPitch, alt = double.IsNaN(d.Alt) ? 0 : Math.Max(0, d.Alt);
            List<double[]> fr = new List<double[]>(d.Homes), fo = new List<double[]>(d.FoeBases);
            if (!Cfg.MiniBases) { fr.RemoveAll(HudData.IsMini); fo.RemoveAll(HudData.IsMini); }
            fo.RemoveAll(HudData.Taken);   // 아군이 먼저 간 미베(X 표시)는 하늘 표시에서도 빼고 그다음 가까운 곳을 보여 줌
            Comparison<double[]> byKm = delegate (double[] p1, double[] p2) { return p1[0].CompareTo(p2[0]); };
            fr.Sort(byKm); fo.Sort(byKm);
            for (int k = 0; k < 4; k++)
            {
                List<double[]> src = k < 2 ? fr : fo; int j = k % 2;
                if (j >= src.Count || !(k < 2 ? Cfg.ArHomes : Cfg.ArFoes)) continue;
                double km = src[j][0], az = src[j][1];
                if (az > 180) az -= 360;
                double elev = -Math.Atan2(alt, Math.Max(1, km * 1000)) * 180 / Math.PI;
                if (!was[k] || Math.Abs(Wrap180(az - arAz[k])) > 60) { arAz[k] = az; arEl[k] = elev; }
                else { arAz[k] = Wrap180(arAz[k] + Wrap180(az - arAz[k]) * ArSmooth); arEl[k] += (elev - arEl[k]) * ArSmooth; }
                az = arAz[k]; elev = arEl[k];
                PointF pt; double ar;
                ArScreen[k] = ProjectSky(az, elev, pitch, out pt, out ar);
                ArPt[k] = pt; ArArrow[k] = ar; ArKm[k] = km; ArFoe[k] = k >= 2; ArMini[k] = HudData.IsMini(src[j]); ArOn[k] = true;
            }
        }

        string ArSig()
        {
            StringBuilder sb = new StringBuilder("|A");
            for (int k = 0; k < 4; k++) if (ArOn[k]) sb.Append(k).Append(ArScreen[k] ? "s" : "o").Append((int)Math.Round(ArKm[k])).Append(ArScreen[k] ? "" : "," + (int)(ArArrow[k] * 20));
            return sb.ToString();
        }

        string NotchSig()
        {
            if (!NotchActive) return HomeKnown ? "|H" : "";
            return "|N" + (NotchOnScreen[0] ? 1 : 0) + (NotchOnScreen[1] ? 1 : 0) + "," + (int)(NotchArrow[0] * 20) + "," + (int)(NotchArrow[1] * 20) + (HomeKnown ? "|H" : "");
        }
        public bool AlertActive(string id, double v)
        {
            IndCfg c;
            if (!Cfg.Inds.TryGetValue(id, out c) || !c.Alert || double.IsNaN(c.Limit) || double.IsNaN(v)) return false;
            return c.Above ? v >= c.Limit : v <= c.Limit;
        }
        public Color? AlertColor(string id, double v)
        {
            if (!AlertActive(id, v)) return null;
            return BlinkOn ? Color.FromArgb(255, 50, 50) : Color.FromArgb(255, 150, 150);
        }
        bool AnyAlert(HudData d)
        {
            foreach (IndDef x in Inds.All) if (AlertActive(x.Id, x.Get(d))) return true;
            return false;
        }

        // 예전 설정(G·받음각·마하, 연료 계산 상자)을 새 글자 항목으로 옮김
        void MigrateInds()
        {
            if (Cfg.HasInd) return;
            ItemCfg mid = Cfg.Item("mid"), fuel = Cfg.Item("fuel");
            string[,] map = { { "mid", "g", "g" }, { "mid", "aoa", "aoa" }, { "mid", "mach", "mach" },
                { "fuel", "fuel", "fuel_kg" }, { "fuel", "now", "fuel_time" }, { "fuel", "range", "range" }, { "fuel", "ab", "ab_time" }, { "fuel", "thr", "thr" } };
            for (int i = 0; i < map.GetLength(0); i++)
            {
                ItemCfg ic = map[i, 0] == "mid" ? mid : fuel;
                Cfg.Ind(map[i, 2]).Text = ic.Visible && !ic.HiddenRows.Contains(map[i, 1]);
            }
            ItemCfg t = Cfg.Item("text");
            if (t.X == int.MinValue && fuel.X != int.MinValue) { t.X = fuel.X; t.Y = fuel.Y; t.Scale = fuel.Scale; t.Col = fuel.Col; }
            Cfg.HasInd = true;
            Cfg.Save();
        }

        // 적기 방향 링을 모니터 가운데에 맞춤
        public void CenterRing()
        {
            foreach (HudItem it in items)
                if (it.Key == "ring")
                {
                    Rectangle b = Screen.PrimaryScreen.Bounds;
                    Size sz = it.ExpectedSize();
                    it.Location = new Point(b.X + b.Width / 2 + (int)Math.Round(Cfg.RingDX * ResK) - sz.Width / 2, b.Y + b.Height / 2 + (int)Math.Round(Cfg.RingDY * ResK) - sz.Height / 2);
                    it.Cfg.X = it.Left; it.Cfg.Y = it.Top;
                }
            Save();
        }

        public Color ColorOf(HudItem it) { return it.Cfg.Col.HasValue ? it.Cfg.Col.Value : Cfg.Color; }

        public void Save()
        {
            ApplyLook();
            Cfg.Save();
            force = true;
            if (form != null && form.Visible) form.RefreshAll();
        }

        void ApplyLook()
        {
            Painter.OutlineMul = Cfg.Outline;
            Painter.TextMul = Cfg.TextScale;
            Painter.SetFont(Cfg.FontName);
        }

        public void ShowControl()
        {
            if (form == null || form.IsDisposed) form = new ControlForm(this);
            form.RefreshAll();
            form.Show();
            if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
            form.Activate();
        }

        public void ControlHidden()
        {
            PreviewOn = false;
            tray.ShowBalloonTip(3000, "WT HUD", "HUD는 계속 켜져 있습니다.\n작업 표시줄 HUD 아이콘을 더블클릭하면 설정 창이 다시 열립니다.", ToolTipIcon.Info);
        }

        public void ResetLayout()
        {
            Cfg.Scale = 1f;
            Cfg.RingDiameter = Settings.DefRingDiameter; Cfg.RingDX = Settings.DefRingDX; Cfg.RingDY = Settings.DefRingDY;
            foreach (HudItem it in items) { it.Cfg.X = int.MinValue; it.Cfg.Y = int.MinValue; it.Cfg.Scale = 1f; it.Cfg.SX = 1f; it.Cfg.SY = 1f; Place(it); }
            Save();
        }

        Point DefaultPos(HudItem it)
        {
            Rectangle b = Screen.PrimaryScreen.Bounds;
            int cx = b.X + b.Width / 2, cy = b.Y + b.Height / 2;
            Func<int, int> K = delegate (int v) { return (int)Math.Round(v * ResK); };   // 1440p 기준 px → 지금 화면 px
            switch (it.Key)
            {
                case "hdg": return new Point(cx - K(178), b.Y + K(70));
                case "spd": return new Point(cx - K(470), cy - K(150));
                case "alt": return new Point(cx + K(330), cy - K(150));
                case "fpm": return new Point(cx - K(70), cy - K(330));
                case "text": return new Point(cx + K(300), cy + K(170));
                case "text2": return new Point(cx - K(700), cy + K(170));
                case "text3": return new Point(cx + K(300), cy + K(420));
                case "text4": return new Point(cx - K(700), cy + K(420));
                case "homebar": return new Point(cx + K(430), cy + K(180));
                case "gbar":
                    {
                        // 조준점(가운데보다 약 92px 위) 아래 120px
                        Size sz = it.ExpectedSize();
                        return new Point(cx - sz.Width / 2, cy + K(-92 + 120) - sz.Height / 2);
                    }
                case "twszoom":
                    {
                        // 게임 TWS 화면 바로 아래
                        Size sz = it.ExpectedSize();
                        Rectangle rr = MapRef(Cfg.RadarX, Cfg.RadarY, Cfg.RadarW, Cfg.RadarH);
                        return new Point(rr.X + rr.Width / 2 - sz.Width / 2, rr.Bottom + K(30));
                    }
                case "rwrcopy": return new Point(cx - K(830), cy - K(130));
                case "ovs":
                    {
                        // 3인칭 마우스 조준점은 화면 가운데보다 조금 위(약 92px, 1440p 기준) → 그 아래 200px
                        Size sz = it.ExpectedSize();
                        return new Point(cx - sz.Width / 2, cy + K(-92 + 200) - sz.Height / 2);
                    }
                case "ring":
                    {
                        Size sz = it.ExpectedSize();
                        return new Point(cx + K(Cfg.RingDX) - sz.Width / 2, cy + K(Cfg.RingDY) - sz.Height / 2);
                    }
                default: return new Point(cx + K(300), cy + K(170));
            }
        }

        void Place(HudItem it)
        {
            Point p = (it.Cfg.X == int.MinValue || it.Cfg.Y == int.MinValue) ? DefaultPos(it) : new Point(it.Cfg.X, it.Cfg.Y);
            Rectangle v = SystemInformation.VirtualScreen;
            p.X = Math.Max(v.Left, Math.Min(v.Right - 60, p.X));
            p.Y = Math.Max(v.Top, Math.Min(v.Bottom - 40, p.Y));
            it.Location = p;
        }

        // 다른 창으로 갔어도 게임 창이 화면에 그대로 보이면(옆 모니터의 창을 보는 중) true.
        // 게임 창 가운데 점을 위에서부터 덮고 있는 창을 찾아서 그게 게임이면 보이는 것.
        // 이 프로그램 창, 숨은 창, 클릭 통과 오버레이(디스코드·NVIDIA 등)는 건너뜀
        IntPtr gameHwnd; int gameLook;
        bool GameUncovered()
        {
            try
            {
                if (gameHwnd == IntPtr.Zero || !N.IsWindow(gameHwnd))
                {
                    gameHwnd = IntPtr.Zero;
                    if (Environment.TickCount - gameLook < 2000) return false;
                    gameLook = Environment.TickCount;
                    Process[] ps = Process.GetProcessesByName("aces");
                    foreach (Process gp in ps) { if (gameHwnd == IntPtr.Zero) gameHwnd = gp.MainWindowHandle; gp.Dispose(); }
                    if (gameHwnd == IntPtr.Zero) return false;
                }
                if (N.IsIconic(gameHwnd) || !N.IsWindowVisible(gameHwnd)) return false;
                N.CLIPRECT gr;
                if (!N.GetWindowRect(gameHwnd, out gr)) return false;
                int x = (gr.L + gr.R) / 2, y = (gr.T + gr.B) / 2;
                for (IntPtr h = N.GetTopWindow(IntPtr.Zero); h != IntPtr.Zero; h = N.GetWindow(h, 2))
                {
                    if (h == gameHwnd) return true;
                    if (!N.IsWindowVisible(h) || N.IsIconic(h)) continue;
                    uint pid; N.GetWindowThreadProcessId(h, out pid);
                    if (pid == ownPid) continue;
                    if ((N.GetWindowLong(h, N.GWL_EXSTYLE) & N.WS_EX_TRANSPARENT) != 0) continue;
                    int cloaked; if (N.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) continue;
                    N.CLIPRECT r;
                    if (!N.GetWindowRect(h, out r) || r.R - r.L < 2 || r.B - r.T < 2) continue;
                    if (x >= r.L && x < r.R && y >= r.T && y < r.B) return false;   // 다른 창이 게임을 덮음
                }
            }
            catch { }
            return false;
        }

        // 0 = 다른 프로그램, 1 = 워썬더, 2 = 이 프로그램(설정 창 등)
        int ForegroundKind()
        {
            IntPtr fg = N.GetForegroundWindow();
            if (fg == IntPtr.Zero) return 0;
            uint pid;
            N.GetWindowThreadProcessId(fg, out pid);
            if (pid == ownPid) return 2;
            try
            {
                using (Process p = Process.GetProcessById((int)pid))
                    return p.ProcessName.Equals("aces", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            }
            catch { return 0; }
        }

        // 설정 창이 앞에 있으면 HUD를 미리보기로 보여 줌
        // 설정 창의 "미리보기" 버튼을 눌렀을 때만 예시 HUD를 보여 줌 (기본은 안 보임, 창을 닫으면 꺼짐)
        public bool PreviewOn;
        // ---- 링 표시를 부드럽게 돌리기 ----
        // 게임 방위는 띄엄띄엄 들어와서 그대로 그리면 링 위 표시가 뚝뚝 끊김.
        // 회전 속도로 지금 방위를 미리 짐작하고(최대 0.3초) 조금씩 따라가는 "부드러운 방위"를 만들어,
        // 그릴 때 (자료 방위 - 부드러운 방위)만큼 더 돌려 그림. 매 틱(33ms) 링만 다시 그림.
        public static double RingRot;
        double ringHdg = double.NaN, lastDataHdg = double.NaN, hdgRate, lastDataHdgT, lastRingT;
        static double NowMs() { return Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency; }
        void UpdateRingRot(HudData d)
        {
            if (double.IsNaN(d.Hdg)) { ringHdg = double.NaN; lastDataHdg = double.NaN; hdgRate = 0; RingRot = 0; return; }
            double now = NowMs();
            if (d.Hdg != lastDataHdg)
            {
                if (!double.IsNaN(lastDataHdg))
                {
                    double dt = (now - lastDataHdgT) / 1000.0;
                    if (dt > 0.02 && dt < 1) { double r = AngDelta(lastDataHdg, d.Hdg) / dt; if (Math.Abs(r) < 200) hdgRate += (r - hdgRate) * 0.5; }
                }
                lastDataHdg = d.Hdg; lastDataHdgT = now;
            }
            else if (now - lastDataHdgT > 400) hdgRate *= 0.8;   // 자료가 멈추면 짐작도 줄임
            double age = Math.Min(0.3, (now - lastDataHdgT) / 1000.0);
            double target = d.Hdg + hdgRate * age;
            double step = Math.Min(0.1, Math.Max(0, (now - lastRingT) / 1000.0)); lastRingT = now;
            if (double.IsNaN(ringHdg) || Math.Abs(AngDelta(ringHdg, target)) > 60) ringHdg = target;
            else ringHdg += AngDelta(ringHdg, target) * (1 - Math.Exp(-step / 0.06));
            ringHdg = ((ringHdg % 360) + 360) % 360;
            RingRot = AngDelta(ringHdg, d.Hdg);
        }
        // 링만 따로 빠르게 (약 100번/초) 다시 그림
        volatile HudData ringData; volatile HudItem ringItem; volatile bool ringShow;
        string ringLastSig = "";
        void RingLoop()
        {
            double next = NowMs();
            while (true)
            {
                double now = NowMs();
                if (now < next) { Thread.Sleep(1); continue; }
                next += 10; if (now - next > 50) next = now + 10;
                try { RingTick(); } catch (Exception ex) { Program.Log(ex); Thread.Sleep(500); }
            }
        }
        public static int RingFps; public static double RingMs;
        int ringFrames; double ringMsSum, ringStatT;
        void RingTick()
        {
            HudData rd = ringData; HudItem ri = ringItem;
            if (rd == null || ri == null || !ringShow) return;
            UpdateRingRot(rd);
            string rs = (double.IsNaN(ringHdg) ? "" : ((int)Math.Round(ringHdg * 10)).ToString()) + (FuelShort ? "|" + (Environment.TickCount / 30) : "");
            double now = NowMs();
            if (now - ringStatT >= 1000) { RingFps = ringFrames; RingMs = ringFrames > 0 ? ringMsSum / ringFrames : 0; ringFrames = 0; ringMsSum = 0; ringStatT = now; }
            if (rs == ringLastSig) return;
            if (!ri.RenderQuick(rd)) return;
            ringLastSig = rs;
            ringMsSum += NowMs() - now; ringFrames++;
        }
        string lastRingSig = "";

        // 블랙아웃 게이지 (게임에 값이 없어서 G 로 추정): 시작 G 넘으면 쌓이고(높을수록 빨리), 풀면 빠짐
        public static double GLoad;
        double gLastT, gRaw;   // gRaw = 100 넘어서도 계속 쌓는 값 (기절한 순간을 100%로 맞추는 데 씀)
        double gBright = double.NaN; int gSampT, gLearnT, gCalmT;
        static double GStep(double raw, double g, double dt, double on, double full, double rec)
        {
            if (g > on) raw += 100.0 / full * Math.Pow((g - on) / 3.0, 1.5) * dt;
            else raw -= rec * (g < on - 2 ? 1.5 : 1) * dt;
            return Math.Max(0, Math.Min(300, raw));
        }
        // 한 번 세게 당긴 기록 (G 4 넘은 때부터): 시간 간격·G
        List<float[]> gEp; bool gEpMax5; double gAccT, gAccG;
        readonly Dictionary<string, List<KeyValuePair<bool, List<float[]>>>> gEps = new Dictionary<string, List<KeyValuePair<bool, List<float[]>>>>();
        void UpdateGLoad(HudData d)
        {
            double now = NowMs(), dt = Math.Max(0, Math.Min(0.3, (now - gLastT) / 1000.0)); gLastT = now;
            if (!d.Valid || double.IsNaN(d.G)) { GLoad = 0; gRaw = 0; gEp = null; return; }
            gRaw = GStep(gRaw, d.G, dt, Cfg.GOnFor(d.VType), Cfg.GFullFor(d.VType), Cfg.GRecover);
            GLoad = Math.Min(100, gRaw);
            // 당긴 기록 모으기: G 4 넘으면 시작, 3.5 밑으로 3초 있으면 끝 (기절 안 함 = "이만큼은 버팀" 기록)
            int tk = Environment.TickCount;
            if (gEp == null && d.G > 4 && tk - gLearnT > 8000) { gEp = new List<float[]>(); gEpMax5 = false; gAccT = 0; gAccG = 0; }
            if (gEp != null)
            {
                // 0.1초마다 한 칸 (G는 그 사이 평균)
                gAccT += dt; gAccG += d.G * dt;
                if (gAccT >= 0.1) { if (gEp.Count < 1500) gEp.Add(new float[] { (float)gAccT, (float)(gAccG / gAccT) }); gAccT = 0; gAccG = 0; }
                if (d.G > 5.5) gEpMax5 = true;
                if (d.G >= 3.5) gCalmT = tk;
                else if (tk - gCalmT > 3000)
                {
                    if (gEpMax5) AddEpisode(d.VType, false, gEp);
                    gEp = null;
                }
            }
            LearnBlackout(d);
        }
        void AddEpisode(string vt, bool blackout, List<float[]> ep)
        {
            if (string.IsNullOrEmpty(vt)) return;
            List<KeyValuePair<bool, List<float[]>>> l;
            if (!gEps.TryGetValue(vt, out l)) { l = new List<KeyValuePair<bool, List<float[]>>>(); gEps[vt] = l; }
            l.Add(new KeyValuePair<bool, List<float[]>>(blackout, ep));
            // 기절 기록 6개, 버틴 기록 6개까지
            for (int want = 0; want < 2; want++)
            {
                bool b = want == 0; int cnt = 0;
                for (int i = l.Count - 1; i >= 0; i--) if (l[i].Key == b && ++cnt > 6) l.RemoveAt(i);
            }
        }
        static double SimEp(List<float[]> ep, double on, double full, double rec, out double maxBefore)
        {
            double raw = 0; maxBefore = 0;
            int n = ep.Count, cut = Math.Max(0, n - 5);   // 끝 무렵(기절 직전 0.5초쯤) 빼고 최댓값
            for (int i = 0; i < n; i++) { raw = GStep(raw, ep[i][1], ep[i][0], on, full, rec); if (i < cut && raw > maxBefore) maxBefore = raw; }
            return raw;
        }
        // 기록들에 가장 잘 맞는 (시작 G, 채우는 시간) 찾기: 기절 기록은 끝에서 딱 100%, 버틴 기록은 100% 안 넘게
        void FitBlackout(string vt)
        {
            List<KeyValuePair<bool, List<float[]>>> l;
            if (string.IsNullOrEmpty(vt) || !gEps.TryGetValue(vt, out l)) return;
            double rec = Cfg.GRecover, prior = Cfg.GOnFor(vt), bestErr = double.MaxValue, bestOn = double.NaN, bestF = double.NaN;
            for (double on = 4.0; on <= 10.01; on += 0.25)
            {
                // 기절 기록마다 끝에서 100%가 되는 채우는 시간 (반으로 나눠 찾기)
                double logSum = 0; int nb = 0; bool bad = false;
                foreach (KeyValuePair<bool, List<float[]>> e in l)
                {
                    if (!e.Key) continue;
                    double lo = Math.Log(0.3), hi = Math.Log(80), mb;
                    if (SimEp(e.Value, on, Math.Exp(lo), rec, out mb) < 100) { bad = true; break; }   // 이 시작 G면 아무리 빨라도 100% 못 감
                    for (int it = 0; it < 30; it++) { double mid = (lo + hi) / 2; if (SimEp(e.Value, on, Math.Exp(mid), rec, out mb) >= 100) lo = mid; else hi = mid; }
                    logSum += lo; nb++;
                }
                if (bad || nb == 0) continue;
                double F = Math.Exp(logSum / nb), err = 0;
                foreach (KeyValuePair<bool, List<float[]>> e in l)
                {
                    double mb, end = SimEp(e.Value, on, F, rec, out mb);
                    if (e.Key)
                    {
                        double le = Math.Log(Math.Max(1, end) / 100); err += le * le;
                        if (mb > 110) { double lp = Math.Log(mb / 110); err += lp * lp; }   // 기절보다 한참 먼저 100% → 틀림
                    }
                    else if (Math.Max(mb, end) > 95) { double lp = Math.Log(Math.Max(mb, end) / 95); err += lp * lp; }   // 버텼는데 100% 넘김 → 틀림
                }
                err += 0.004 * (on - prior) * (on - prior);   // 기록이 적을 땐 지금 값 근처로
                if (err < bestErr) { bestErr = err; bestOn = on; bestF = F; }
            }
            if (double.IsNaN(bestOn)) return;
            Cfg.GOnBy[vt] = bestOn;
            Cfg.GFullBy[vt] = Math.Max(0.5, Math.Min(60, bestF));
            Cfg.Save();
        }
        // 기절 감지: 게임은 기절 여부를 안 알려 줌. G를 거는 중에 게임 화면이 거의 까맣게 되면(블랙아웃) 기절로 봄
        //  밝기 = 게임 창 네 귀퉁이 근처 작은 칸 평균 (해상도와 상관없음). G가 낮을 때 밝기를 기준으로 기억
        void LearnBlackout(HudData d)
        {
            int tk = Environment.TickCount;
            if (tk - gSampT < 120) return;
            bool pulling = d.G > 4.5, calm = d.G < 3;
            if (!pulling && !calm) return;
            gSampT = tk;
            double br = GameBrightness();
            if (double.IsNaN(br)) return;
            if (calm) { gBright = double.IsNaN(gBright) ? br : gBright * 0.8 + br * 0.2; return; }
            if (double.IsNaN(gBright) || gBright < 40 || tk - gLearnT < 15000 || gEp == null) return;
            if (br < gBright * 0.18)
            {
                gLearnT = tk;
                AddEpisode(d.VType, true, gEp);
                gEp = null;
                FitBlackout(d.VType);
                gRaw = 100; GLoad = 100;
            }
        }        IntPtr brHwnd; int brLook;
        double GameBrightness()
        {
            try
            {
                if (brHwnd == IntPtr.Zero || !N.IsWindow(brHwnd))
                {
                    brHwnd = IntPtr.Zero;
                    if (Environment.TickCount - brLook < 3000) return double.NaN;
                    brLook = Environment.TickCount;
                    foreach (Process gp in Process.GetProcessesByName("aces")) { if (brHwnd == IntPtr.Zero) brHwnd = gp.MainWindowHandle; gp.Dispose(); }
                    if (brHwnd == IntPtr.Zero) return double.NaN;
                }
                if (N.IsIconic(brHwnd)) return double.NaN;
                N.CLIPRECT r;
                if (!N.GetWindowRect(brHwnd, out r) || r.R - r.L < 200 || r.B - r.T < 200) return double.NaN;
                int w = r.R - r.L, h = r.B - r.T, s = 16; double sum = 0; int n = 0;
                using (Bitmap b = new Bitmap(s, s))
                using (Graphics g = Graphics.FromImage(b))
                    foreach (PointF f in new PointF[] { new PointF(0.12f, 0.2f), new PointF(0.88f, 0.2f), new PointF(0.12f, 0.8f), new PointF(0.88f, 0.8f) })
                    {
                        g.CopyFromScreen(r.L + (int)(w * f.X), r.T + (int)(h * f.Y), 0, 0, new Size(s, s));
                        for (int yy = 0; yy < s; yy += 4) for (int xx = 0; xx < s; xx += 4) { Color c = b.GetPixel(xx, yy); sum += c.R * 0.299 + c.G * 0.587 + c.B * 0.114; n++; }
                    }
                return n > 0 ? sum / n : double.NaN;
            }
            catch { return double.NaN; }
        }

        public static bool FuelShort;   // 갈 수 있는 거리 < 가장 가까운 우리 비행장
        public static Color HomeColor(Color normal) { return FuelShort ? RingItem.Rainbow(Environment.TickCount / 3.0) : normal; }

        public static double AoaLimState = double.NaN;   // 1 = 켜짐, 0 = 꺼짐, NaN = 키를 안 정함
        public static bool FlapKeyMode, AbKeyMode;        // 키를 정했으면 키 누름으로 따라감
        public static int FlapStage, AbOn;
        public static double FuelStart;   // 출격할 때 실은 연료 (kg)
        public static readonly Color FoeBaseColor = Color.FromArgb(220, 110, 255);   // 적 기지 = 보라
        // 기체마다 플랩 단계가 다름 (전투 플랩이 없는 기체 등) → 설정 > 기타 > 플랩 단계에서 기체별로 고름
        public static readonly string[][] FlapSets = { new string[] { "접힘", "전투", "이륙", "착륙" }, new string[] { "접힘", "전투", "이륙" }, new string[] { "접힘", "이륙", "착륙" }, new string[] { "접힘", "이륙" } };
        public static readonly string[] FlapSetNames = { "접힘 · 전투 · 이륙 · 착륙", "접힘 · 전투 · 이륙", "접힘 · 이륙 · 착륙", "접힘 · 이륙" };
        public static string[] FlapSeq = FlapSets[0];
        // 직접 고른 값이 없으면 기체 자료로 자동: 전투 플랩이 있으면 접힘·전투·이륙, 없으면 접힘·이륙
        public int FlapModeOf(string vt) { int m; return !string.IsNullOrEmpty(vt) && Cfg.FlapModes.TryGetValue(vt, out m) ? m : AutoFlapMode(vt); }
        static readonly Dictionary<string, int> autoFlap = new Dictionary<string, int>();
        public static int AutoFlapMode(string id)
        {
            int m;
            if (string.IsNullOrEmpty(id)) return 0;
            lock (autoFlap) { if (autoFlap.TryGetValue(id, out m)) return m; }
            m = 0;   // 자료에 없으면 4단계 전부
            try
            {
                string fm = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads\\WTRTI_한글판\\FM");
                string fmName = null;
                foreach (string ln in File.ReadAllLines(Path.Combine(fm, "fm_names_db.csv")))
                {
                    string[] p = ln.Split((char)59);
                    if (p.Length > 1 && p[0] == id) { fmName = p[1]; break; }
                }
                if (fmName != null)
                    foreach (string ln in File.ReadAllLines(Path.Combine(fm, "fm_data_db.csv")))
                    {
                        string[] p = ln.Split((char)59);
                        if (p.Length > 10 && p[0] == fmName)
                        {
                            double cf; double.TryParse(p[9], NumberStyles.Float, CultureInfo.InvariantCulture, out cf);   // CombatFlaps
                            m = cf > 0 ? 1 : 3;
                            break;
                        }
                    }
            }
            catch { }
            lock (autoFlap) autoFlap[id] = m;
            return m;
        }                // 플랩 0 접힘 1 전투 2 이륙 3 착륙, 에어브레이크 1 = 펼침
        bool aoaLimOn, aoaWasValid;
        // 키 누름은 따로 4 ms마다 봄 (화면 틱 33 ms 사이에 짧게 톡 누른 것을 놓치던 문제). 누른 횟수를 모아 두었다가 틱에서 씀
        static int kAoa, kFlap, kAb;
        static Keys wAoa, wFlap, wAb;
        static Thread keyThread;
        static void KeyLoop()
        {
            bool pa = false, pf = false, pb = false;
            while (true)
            {
                bool a = wAoa != Keys.None && (N.GetAsyncKeyState((int)wAoa) & 0x8000) != 0;
                bool f = wFlap != Keys.None && (N.GetAsyncKeyState((int)wFlap) & 0x8000) != 0;
                bool b = wAb != Keys.None && (N.GetAsyncKeyState((int)wAb) & 0x8000) != 0;
                if (a && !pa) Interlocked.Increment(ref kAoa);
                if (f && !pf) Interlocked.Increment(ref kFlap);
                if (b && !pb) Interlocked.Increment(ref kAb);
                pa = a; pf = f; pb = b;
                Thread.Sleep(4);
            }
        }
        int flapZeroSince, flapOnSince;
        void UpdateAoaLim(HudData d, int fg)
        {
            wAoa = Cfg.AoaLimKey; wFlap = Cfg.FlapsKey; wAb = Cfg.AirbrakeKey;
            if (keyThread == null) { keyThread = new Thread(KeyLoop); keyThread.IsBackground = true; keyThread.Name = "keys"; keyThread.Start(); }
            if (d.Valid && !aoaWasValid) { aoaLimOn = Cfg.AoaLimStartOn; FlapStage = 0; AbOn = 0; FuelStart = 0; }   // 새로 출격하면 처음 상태로
            // 연료 게이지 기준: 출격할 때 실은 양. 비행장에서 다시 채우면 그만큼 올림
            if (d.Valid && !double.IsNaN(d.Fuel) && d.Fuel > FuelStart) FuelStart = d.Fuel;
            aoaWasValid = d.Valid;
            bool live = d.Valid && fg == 1;
            int na = Interlocked.Exchange(ref kAoa, 0), nf = Interlocked.Exchange(ref kFlap, 0), nb = Interlocked.Exchange(ref kAb, 0);
            if (live) { if (na % 2 == 1) aoaLimOn = !aoaLimOn; FlapStage = (FlapStage + nf) % FlapSeq.Length; if (nb % 2 == 1) AbOn = 1 - AbOn; }
            // 에어브레이크: 게임이 실제 위치(airbrake, %)를 주므로 그 값을 그대로 씀 (키 세기는 어긋날 수 있음)
            double abp;
            if (d.Valid && d.Raw.TryGetValue("airbrake, %", out abp) && !double.IsNaN(abp)) AbOn = abp > 0.5 ? 1 : 0;
            // 플랩: 빠를 때는 게임이 플랩을 올려 버려서 실제 값으로 단계를 알 수 없음.
            // 느릴 때(250 km/h 미만)만 실제 값으로 맞춤: 1초 동안 0 % → 접힘, 1초 동안 펼쳐져 있는데 접힘으로 알고 있으면 첫 단계로
            double fp; int now = Environment.TickCount;
            if (d.Valid && d.Ias < 250 && d.Raw.TryGetValue("flaps, %", out fp) && !double.IsNaN(fp))
            {
                if (fp <= 0.5) { flapOnSince = 0; if (flapZeroSince == 0) flapZeroSince = now; else if (now - flapZeroSince > 1000) FlapStage = 0; }
                else { flapZeroSince = 0; if (flapOnSince == 0) flapOnSince = now; else if (now - flapOnSince > 1000 && FlapStage == 0) FlapStage = 1; }
            }
            else { flapZeroSince = 0; flapOnSince = 0; }
            AoaLimState = Cfg.AoaLimKey == Keys.None ? double.NaN : aoaLimOn ? 1 : 0;
            FlapKeyMode = Cfg.FlapsKey != Keys.None;
            AbKeyMode = Cfg.AirbrakeKey != Keys.None;
        }
        public bool Previewing { get { return PreviewOn && form != null && form.Visible; } }
        public bool OverspeedShow, OverspeedCrit;   // Crit = 부서지기 100 km/h 전부터 (아주 빠르게 깜빡)
        public static bool FastBlink { get { return (Environment.TickCount / 110) % 2 == 0; } }
        // 표에 없는 기체: 같은 비행 모델을 쓰는 기체의 값 → 없으면 WTRTI 비행 자료(게임 경고 속도 × 1.063)
        readonly Dictionary<string, double> fbVne = new Dictionary<string, double>();
        double FallbackVne(string id)
        {
            double v;
            if (fbVne.TryGetValue(id, out v)) return v;
            v = 0;
            try
            {
                string fm = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads\\WTRTI_한글판\\FM");
                string fmName = null;
                foreach (string ln in File.ReadAllLines(Path.Combine(fm, "fm_names_db.csv")))
                {
                    string[] p = ln.Split(';');
                    if (p.Length > 1 && p[0] == id) { fmName = p[1]; break; }
                }
                VneRow vr;
                if (fmName != null && vne.TryGetValue(fmName, out vr) && vr.Kmh > 0) v = vr.Kmh;
                else if (fmName != null)
                    foreach (string ln in File.ReadAllLines(Path.Combine(fm, "fm_data_db.csv")))
                    {
                        string[] p = ln.Split(';');
                        if (p.Length > 6 && p[0] == fmName)
                        {
                            MatchCollection ms = Regex.Matches(p[6], @"\d+(\.\d+)?");
                            double x;
                            if (ms.Count > 0 && double.TryParse(ms[ms.Count - 1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out x) && x > 300)
                                v = Math.Round(x * 1.063 / 10) * 10;
                            break;
                        }
                    }
            }
            catch { }
            fbVne[id] = v;
            return v;
        }
        // ---- 점검용 기록 (ini debug_log=1): 0.5초마다 hud_debug.log에 한 줄 ----
        long lastDbg = -100000; readonly Stopwatch dsw = Stopwatch.StartNew();
        void DebugLine(HudData d, bool ovs, bool nearVne, bool ovl)
        {
            long now = dsw.ElapsedMilliseconds;
            if (now - lastDbg < 500) return;
            lastDbg = now;
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.Append(DateTime.Now.ToString("HH:mm:ss.fff")).Append(" fg=").Append(fgKind).Append(" ovl=").Append(ovl ? 1 : 0)
                  .Append(" ring=").Append(RingFps).Append("f/").Append(RingMs.ToString("0.0", CultureInfo.InvariantCulture)).Append("ms").Append(" g=").Append(Math.Round(d.G, 1).ToString(CultureInfo.InvariantCulture)).Append("/").Append((int)GLoad).Append(" ias=").Append(Math.Round(d.Ias)).Append(" M=").Append(Math.Round(d.Mach, 2)).Append(" hdg=").Append(Math.Round(d.Hdg, 1))
                  .Append(" type=").Append(d.VType).Append(" army=").Append(Telemetry.Army).Append(" ").Append(Telemetry.EnemyDbg).Append(" vne=").Append(CurVneKmh).Append(" ovs=").Append(ovs ? 1 : 0).Append("/scr").Append(ovsScreen ? 1 : 0).Append("/near").Append(nearVne ? 1 : 0)
                  .Append(" rwrMs=").Append(rwr.LastScanMs);
                double lk; long la; rwr.GetLock(out lk, out la);
                sb.Append(" lockRaw=").Append(double.IsNaN(lk) ? "-" : lk.ToString("0.0", CultureInfo.InvariantCulture) + "@" + la + "ms");
            sb.Append(" fl=").Append(FreeLook ? Math.Round(CamYaw) + "/" + Math.Round(CamPitch) : "-");
            sb.Append(" cone=").Append(double.IsNaN(coneYaw) ? "-" : Math.Round(coneYaw) + (Environment.TickCount - coneAt < 500 ? "" : "old")).Append("/c").Append(Math.Round(coneConf)).Append(" cam=").Append(Math.Round(CamYaw));
            sb.Append(" notch=").Append(NotchActive ? (Math.Round(notchAz) + (NotchOnScreen[0] ? "s" : "o")) : "-").Append(" msl=").Append(notchMsl.Count);
            sb.Append(" ar=");
            for (int k = 0; k < 4; k++) if (ArOn[k]) sb.Append(k).Append(ArScreen[k] ? "s" : "o").Append((int)ArPt[k].X).Append(",").Append((int)ArPt[k].Y).Append("/").Append((int)Math.Round(ArKm[k])).Append(" ");
            HudItem arf = FindItem("arF0");
            if (arf != null) sb.Append(arf.Visible ? "V" : "h");
            sb.Append(" cur=").Append(TwsSrc).Append(TwsCursorOn ? ((int)(TwsCursor.X - Cfg.RadarX)) + "," + ((int)(TwsCursor.Y - Cfg.RadarY)) : "-");
            sb.Append(" tws=").Append(double.IsNaN(d.LockScopeAz) ? "-" : Math.Round(d.LockScopeAz).ToString(CultureInfo.InvariantCulture) + "/" + d.LockScopeKm.ToString("0.0", CultureInfo.InvariantCulture)).Append(TwsLockOn ? "*" : "");

                int sq; bool rok; List<double[]> rd = rwr.GetRadar(out sq, out rok);
                sb.Append(" scope=").Append(rok ? 1 : 0).Append("/").Append(rd.Count);
                sb.Append(" MSL[");
                for (int i = 0; i < d.Missiles.Count; i++) sb.Append(Math.Round(d.Missiles[i])).Append("/").Append(Math.Round(d.MissileR[i], 2)).Append("/").Append(Math.Round(d.MissileAge[i], 1)).Append(" ");
                sb.Append("] RAD[");
                foreach (double[] t in d.Radar) sb.Append(Math.Round(t[0])).Append("/").Append(Math.Round(t[1], 1)).Append("/").Append(Math.Round(t[2], 1)).Append(t.Length > 3 && t[3] > 0 ? "/LOCK" : "").Append(" ");
                sb.Append("]");
                File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "hud_debug.log"), sb.ToString() + "\r\n", new UTF8Encoding(false));
            }
            catch { }
        }
        public double CurVneKmh, CurVneMach;

        // ---- 기체별 최대 속도 표 ----
        public class VneRow { public string Id, Name; public double Kmh, Mach; }
        readonly Dictionary<string, VneRow> vne = new Dictionary<string, VneRow>();
        readonly List<string> vneOrder = new List<string>();
        static string VnePath { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "기체별_최대속도.csv"); } }

        static List<string> CsvSplit(string line)
        {
            List<string> r = new List<string>(); StringBuilder cur = new StringBuilder(); bool q = false;
            foreach (char ch in line)
            {
                if (ch == '"') q = !q;
                else if (ch == ',' && !q) { r.Add(cur.ToString()); cur.Length = 0; }
                else cur.Append(ch);
            }
            r.Add(cur.ToString());
            return r;
        }

        public void LoadVne()
        {
            vne.Clear(); vneOrder.Clear();
            try
            {
                if (!File.Exists(VnePath)) return;
                string[] ls = File.ReadAllLines(VnePath, Encoding.UTF8);
                for (int i = 1; i < ls.Length; i++)
                {
                    List<string> p = CsvSplit(ls[i]);
                    if (p.Count < 3 || p[0].Trim().Length == 0) continue;
                    VneRow v = new VneRow(); v.Id = p[0].Trim(); v.Name = p[1];
                    double x;
                    v.Kmh = double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out x) ? x : 0;
                    v.Mach = 0; // 마하는 쓰지 않음 (사용자: 필요없음)
                    if (!vne.ContainsKey(v.Id)) vneOrder.Add(v.Id);
                    vne[v.Id] = v;
                }
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        public List<KeyValuePair<string, VneRow>> VneRows()
        {
            List<KeyValuePair<string, VneRow>> l = new List<KeyValuePair<string, VneRow>>();
            foreach (string id in vneOrder) l.Add(new KeyValuePair<string, VneRow>(id, vne[id]));
            return l;
        }

        public void SaveVne(List<VneRow> rows)
        {
            try
            {
                StringBuilder sb = new StringBuilder("기체ID,이름,기체파괴속도_kmh\r\n");
                foreach (VneRow v in rows)
                    sb.Append(v.Id).Append(",\"").Append((v.Name ?? "").Replace("\"", "")).Append("\",")
                      .Append(v.Kmh > 0 ? v.Kmh.ToString(CultureInfo.InvariantCulture) : "").Append("\r\n");
                File.WriteAllText(VnePath, sb.ToString(), new UTF8Encoding(true));
            }
            catch (Exception ex) { Program.Log(ex); }
            LoadVne();
        }

        VneForm vneForm;
        public void ShowVneForm()
        {
            if (vneForm == null || vneForm.IsDisposed) vneForm = new VneForm(this);
            vneForm.Show();
            vneForm.Activate();
        }
        // M(큰 지도)·Tab(점수판)을 누르고 있는 동안 HUD 숨기기.
        // (M을 누를 때마다 열고 닫히는 것으로 세던 방식은 실제 지도와 어긋나 HUD가 계속 숨는 일이 있어서 바꿈)
        bool KeyDown(int vk) { return (N.GetAsyncKeyState(vk) & 0x8000) != 0; }

        bool GameOverlayOpen(HudData d)
        {
            if (!Cfg.HideOnMap || !d.Valid || fgKind != 1) { menuSince = 0; return false; }
            if (GameMenuOpen()) { if (menuSince == 0) menuSince = Environment.TickCount; }
            else menuSince = 0;
            bool menu = menuSince != 0 && Environment.TickCount - menuSince >= 250;
            return menu || KeyDown(0x4D) || KeyDown(0x09);
        }
        int menuSince;
        // 게임 메뉴(ESC 전투 메뉴·설정 창) 열림: 비행 중에는 마우스가 화면 가운데 2px에 잡혀 있고 커서가 숨어 있음.
        // 메뉴가 열리면 커서가 보이고 잡힘이 화면 전체로 풀림 (2026-12-12 시험 비행에서 기록해 확인)
        static bool GameMenuOpen()
        {
            N.CURSORINFO ci = new N.CURSORINFO(); ci.cbSize = Marshal.SizeOf(typeof(N.CURSORINFO));
            bool shown = N.GetCursorInfo(ref ci) && (ci.flags & 1) != 0;
            N.CLIPRECT r;
            bool wide = N.GetClipCursor(out r) && (r.R - r.L) > 50 && (r.B - r.T) > 50;
            return shown && wide;
        }
        bool ovsScreen;
        int mapClosedAt = Environment.TickCount - 10000;

        // 게임 왼쪽 위 비행 정보에서 지시속도·속도 줄이 빨간 글자로 바뀌었는지 (게임의 과속 경고)
        // 2560x1440 기준: 검사 줄 = x 50~415, y 75~130 / 비교 줄(고도·RALT) = y 165~215.
        // 화면 전체가 붉을 때(피격·노을)는 비교 줄도 붉으므로 뺌. 빨간 글자 한 줄이면 수백 점이 나옴
        static bool GameSpeedRed()
        {
            const int W = 365, H = 140;
            using (Bitmap b = new Bitmap(W, H, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(b)) App.CopyRef(g, 50, 75, W, H);
                BitmapData bd = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                byte[] buf = new byte[bd.Stride * H];
                Marshal.Copy(bd.Scan0, buf, 0, buf.Length);
                b.UnlockBits(bd);
                int row = 0, rf = 0;
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        int i = y * bd.Stride + x * 3;
                        int B = buf[i], G = buf[i + 1], R = buf[i + 2];
                        if (R > 170 && R - G > 90 && R - B > 60) { if (y < 56) row++; else if (y >= 90) rf++; }
                    }
                return row >= 200 && rf < 10;
            }
        }
        int fgKind;

        string Sig(HudData d)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0}|{1:0}|{2:0}|{3:0.0}|{4:0.00}|{5:0.0}|{6:0.0}|{7:0.0}|{8:0}|{9:0}|{10:0}|{11:0}|{12}|{13:0}|{14:0}",
                d.Valid, d.Ias, d.Alt, d.Hdg, d.Mach, d.Aoa, d.G, d.Vy, d.Fuel, d.Thr, d.FuelTime, d.Tas, editing, d.AbTime, d.RangeKm) + EnemySig(d) + MissileSig(d) + (rwr.MirrorOn ? (rwr.MirrorFresh ? "|Wf" : "|W") : "") + (AnyAlert(d) ? (BlinkOn ? "|A1" : "|A0") : "") + (OverspeedCrit ? (FastBlink ? "|C1" : "|C0") : "") + "|GL" + (int)GLoad + (GLoad >= 75 ? (BlinkOn ? "b" : "B") : "") + RawSig(d);
        }

        static string RawSig(HudData d)
        {
            StringBuilder sb = new StringBuilder();
            foreach (KeyValuePair<string, double> kv in d.Raw) sb.Append('|').Append(Math.Round(kv.Value, 1).ToString(CultureInfo.InvariantCulture));
            foreach (KeyValuePair<string, double> kv in d.RawInd) sb.Append('|').Append(Math.Round(kv.Value, 1).ToString(CultureInfo.InvariantCulture));
            sb.Append('|').Append(Math.Round(d.Accel, 1)).Append('|').Append(Math.Round(d.Sep));
            return sb.ToString();
        }

        static string MissileSig(HudData d)
        {
            StringBuilder ps = new StringBuilder("|P");
            foreach (double[] t in d.Radar) if (t.Length > 3 && t[3] > 0) ps.Append('L').Append(Environment.TickCount / 50).Append(',').Append(Math.Round(t[1], 1));
            foreach (double[] t in d.Radar) ps.Append('R').Append((int)Math.Round(t[0])).Append(',').Append((int)Math.Round(t[1])).Append(',').Append((int)Math.Min(30, t[2] * 2));
            foreach (double a in d.RwrPlanes) ps.Append(',').Append((int)Math.Round(a));
            if (d.Missiles.Count == 0) return ps.ToString();
            StringBuilder sb = new StringBuilder("|M");
            for (int i = 0; i < d.Missiles.Count; i++)
                sb.Append(',').Append(Math.Round(d.Missiles[i], 1).ToString(CultureInfo.InvariantCulture)).Append('/').Append(Math.Round(d.MissileR[i], 2).ToString(CultureInfo.InvariantCulture)).Append('/').Append((int)(d.MissileAge[i] * 4));
            return sb.ToString() + ps.ToString();
        }

        static string EnemySig(HudData d)
        {
            StringBuilder sb = new StringBuilder();
            foreach (KeyValuePair<double, double> e in d.Enemies)
                sb.Append('|').Append(Math.Round(e.Key).ToString(CultureInfo.InvariantCulture)).Append(',').Append(Math.Round(e.Value, 1).ToString(CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        // ---- 미사일 표시를 부드럽게: 읽은 값으로 순간이동하지 않고 조금씩 따라감 ----
        class MslDisp { public double Ang, R, TAng, TR, Age; public bool Seen; }
        readonly List<MslDisp> msl = new List<MslDisp>();

        static double AngDelta(double from, double to)
        {
            double d = (to - from) % 360;
            if (d > 180) d -= 360; if (d < -180) d += 360;
            return d;
        }

        // 미사일 추적 (지도 기준).
        // RWR 방향은 내 기수 기준이라, 읽은 순간의 내 방위를 더해 지도 기준 방향으로 바꿔 추적하고, 그릴 때 지금 방위를 뺌.
        // 미사일마다 따로 추적: 스캔마다 (찾은 것, 추적) 짝을 가까운 순서로 하나씩만 맺음.
        // → RWR 글자가 깜박여 한 번에 일부만 보여도, 보이는 것만 제자리 추적이 갱신되고 나머지는 2초 동안 그 자리에 남음
        class MslTrk { public double X, Y, LastT, DX, DY; public bool Init; public int Hits; }
        readonly List<MslTrk> mtr = new List<MslTrk>();
        readonly List<double[]> hdgHist = new List<double[]>(); // {TickCount, 방위}

        double HdgAt(int tick)
        {
            double best = double.NaN; long bd = long.MaxValue;
            foreach (double[] h in hdgHist) { long df = Math.Abs((long)h[0] - tick); if (df < bd) { bd = df; best = h[1]; } }
            return bd <= 600 ? best : double.NaN;
        }

        bool NotchWanted() { return false; }   // 노치는 사용자 요청으로 없앰

        void SmoothMissiles(HudData d, bool on)
        {
            // 게임 자료가 안 바뀐 틱에는 같은 HudData가 다시 오므로, 미사일 목록은 매번 새로 만듦 (안 그러면 같은 미사일이 두 번 그려짐)
            d.Missiles = new List<double>(); d.MissileR = new List<double>(); d.MissileAge = new List<double>();
            if (!on) { rwr.TakeScans(); mtr.Clear(); return; }
            int nowT = Environment.TickCount;
            double H = double.IsNaN(d.Hdg) ? 0 : d.Hdg;
            hdgHist.Add(new double[] { nowT, H });
            hdgHist.RemoveAll(delegate (double[] h) { return nowT - h[0] > 5000; });
            foreach (KeyValuePair<int, List<double[]>> sc in rwr.TakeScans())
            {
                double hs = HdgAt(sc.Key); if (double.IsNaN(hs)) hs = H;
                int n = sc.Value.Count;
                double[] px = new double[n], py = new double[n];
                for (int k = 0; k < n; k++)
                {
                    double wa = (sc.Value[k][0] + hs) * Math.PI / 180, fr = sc.Value[k][1];
                    px[k] = fr * Math.Sin(wa); py[k] = fr * Math.Cos(wa);
                }
                List<double[]> pairs = new List<double[]>(); // {거리, k, 추적번호}
                for (int k = 0; k < n; k++)
                    for (int m = 0; m < mtr.Count; m++)
                    {
                        double ex = mtr[m].X - px[k], ey = mtr[m].Y - py[k];
                        double dd = Math.Sqrt(ex * ex + ey * ey);
                        double gate = 0.07 + 0.04 * Math.Min(2, (sc.Key - mtr[m].LastT) / 1000.0);
                        if (dd < gate) pairs.Add(new double[] { dd, k, m });
                    }
                pairs.Sort(delegate (double[] a, double[] b) { return a[0].CompareTo(b[0]); });
                bool[] kd = new bool[n], md = new bool[mtr.Count];
                foreach (double[] p in pairs)
                {
                    int k = (int)p[1], m = (int)p[2];
                    if (kd[k] || md[m]) continue;
                    kd[k] = true; md[m] = true;
                    mtr[m].X += (px[k] - mtr[m].X) * 0.6; mtr[m].Y += (py[k] - mtr[m].Y) * 0.6; mtr[m].LastT = sc.Key; mtr[m].Hits++;
                }
                for (int k = 0; k < n; k++)
                    if (!kd[k]) { MslTrk t = new MslTrk(); t.X = px[k]; t.Y = py[k]; t.LastT = sc.Key; t.Hits = 1; mtr.Add(t); }
            }
            mtr.RemoveAll(delegate (MslTrk t) { return nowT - (int)t.LastT > 2000; });
            // 거의 같은 자리의 추적 두 개는 하나로
            for (int a = 0; a < mtr.Count; a++)
                for (int b = mtr.Count - 1; b > a; b--)
                {
                    double ex = mtr[a].X - mtr[b].X, ey = mtr[a].Y - mtr[b].Y;
                    if (ex * ex + ey * ey < 0.03 * 0.03) { if (mtr[b].LastT > mtr[a].LastT) mtr[a] = mtr[b]; mtr.RemoveAt(b); }
                }
            foreach (MslTrk t in mtr)
            {
                if (t.Hits < 2) continue; // 한 번만 잡힌 것은 잘못 읽은 것일 수 있어 두 번 이상 잡혀야 표시
                if (!t.Init) { t.DX = t.X; t.DY = t.Y; t.Init = true; }
                else { t.DX += (t.X - t.DX) * 0.25; t.DY += (t.Y - t.DY) * 0.25; }
                double r = Math.Sqrt(t.DX * t.DX + t.DY * t.DY);
                double wa = Math.Atan2(t.DX, t.DY) * 180 / Math.PI;
                double rel = ((wa - H) % 360 + 360) % 360;
                d.Missiles.Add(rel); d.MissileR.Add(Math.Min(1, r)); d.MissileAge.Add((nowT - t.LastT) / 1000.0);
            }
        }
        // ---- 레이더 표적 추적 ----
        // 레이더 화면에 보이는 동안은 화면에서 읽은 방위·거리를 그대로 씀 (가장 정확).
        // 안 보이게 되면 마지막 지도 위치(+추정 속도)로 계산. 화면 표시는 조금씩 따라가서 튀지 않게.
        readonly List<RadarTrack> rtracks = new List<RadarTrack>();
        readonly Stopwatch rsw = Stopwatch.StartNew();
        int rLastSeq = -1;
        double lockKm = double.NaN; long lockSeen = -100000;
        RadarTrack lockedTrack;
        double lockWAng = double.NaN, lockDispKm = double.NaN, lockPrevKm = double.NaN;

        void UpdateRadar(HudData d)
        {
            long now = rsw.ElapsedMilliseconds;
            if (!Cfg.RadarTrack || !d.Valid) { rtracks.Clear(); return; }
            bool posOk = !double.IsNaN(d.Hdg) && !double.IsNaN(d.PosX) && !double.IsNaN(d.PosY);
            int seq; bool ok;
            List<double[]> dets = rwr.GetRadar(out seq, out ok);
            if (seq != rLastSeq && ok && posOk && rwr.Active)
            {
                rLastSeq = seq;
                // 표적이 몰려 있을 때 서로 바뀌지 않게: 모든 (표적, 추적) 짝을 가까운 순서로 맺음
                int nd = dets.Count;
                double[] wxs = new double[nd], wys = new double[nd], kms = new double[nd];
                for (int k = 0; k < nd; k++)
                {
                    kms[k] = Math.Max(0.5, dets[k][1] - 0.3); // 저장 화면 37장 비교: 화면 거리가 락온 거리보다 평균 0.2~0.3km 큼
                    double th = (d.Hdg + dets[k][0]) * Math.PI / 180, dm = kms[k] * 1000;
                    wxs[k] = d.PosX + dm * Math.Sin(th); wys[k] = d.PosY - dm * Math.Cos(th);
                }
                List<KeyValuePair<double, KeyValuePair<int, RadarTrack>>> pairs = new List<KeyValuePair<double, KeyValuePair<int, RadarTrack>>>();
                for (int k = 0; k < nd; k++)
                    foreach (RadarTrack t in rtracks)
                    {
                        double dt = Math.Min(20, (now - t.Last) / 1000.0);
                        double ex = t.X + t.Vx * dt - wxs[k], ey = t.Y + t.Vy * dt - wys[k];
                        double dd = Math.Sqrt(ex * ex + ey * ey);
                        if (dd < 3000 + 400 * dt) pairs.Add(new KeyValuePair<double, KeyValuePair<int, RadarTrack>>(dd, new KeyValuePair<int, RadarTrack>(k, t)));
                    }
                pairs.Sort(delegate (KeyValuePair<double, KeyValuePair<int, RadarTrack>> a, KeyValuePair<double, KeyValuePair<int, RadarTrack>> b) { return a.Key.CompareTo(b.Key); });
                RadarTrack[] assign = new RadarTrack[nd];
                List<RadarTrack> used = new List<RadarTrack>();
                foreach (KeyValuePair<double, KeyValuePair<int, RadarTrack>> p in pairs)
                {
                    int k = p.Value.Key; RadarTrack t = p.Value.Value;
                    if (assign[k] != null || used.Contains(t)) continue;
                    assign[k] = t; used.Add(t);
                }
                for (int k = 0; k < nd; k++)
                {
                    double wx = wxs[k], wy = wys[k], km = kms[k];
                    RadarTrack best = assign[k];
                    if (best == null)
                    {
                        best = new RadarTrack(); best.FixX = wx; best.FixY = wy; best.FixT = now; best.X = wx; best.Y = wy;
                        rtracks.Add(best);
                    }
                    else
                    {
                        if (now - best.FixT >= 5000)
                        {
                            double s5 = (now - best.FixT) / 1000.0;
                            double vx = (wx - best.FixX) / s5, vy = (wy - best.FixY) / s5;
                            if (Math.Sqrt(vx * vx + vy * vy) < 800)
                            {
                                bool first = best.Vx == 0 && best.Vy == 0;
                                best.Vx = first ? vx : best.Vx * 0.5 + vx * 0.5;
                                best.Vy = first ? vy : best.Vy * 0.5 + vy * 0.5;
                            }
                            best.FixX = wx; best.FixY = wy; best.FixT = now;
                        }
                        // 읽을 때마다 흔들리는 값을 반쯤만 반영
                        double pdt = Math.Min(20, (now - best.Last) / 1000.0);
                        double px = best.X + best.Vx * pdt, py = best.Y + best.Vy * pdt;
                        best.X = px + (wx - px) * 0.5; best.Y = py + (wy - py) * 0.5;
                    }
                    double az = dets[k][0] < 0 ? dets[k][0] + 360 : dets[k][0];
                    // 화면 값도 바로 바꾸지 않고 섞어서 흔들림 줄이기
                    if (best.Hits == 0) { best.RawAz = az; best.RawKm = km; }
                    else { best.RawAz += AngDelta(best.RawAz, az) * 0.5; best.RawKm += (km - best.RawKm) * 0.5; }
                    best.Last = now; best.Hits++;
                }
            }
            // 놓친 표적 자리에 같은 기체가 다시 잡히면(5km 안) 놓친 쪽은 지움 → 유령 표시가 쌓이지 않게
            rtracks.RemoveAll(delegate (RadarTrack t)
            {
                if (now - t.Last <= 3000 || t == lockedTrack) return false;
                double dt = Math.Min(15, (now - t.Last) / 1000.0);
                double tx = t.X + t.Vx * dt, ty = t.Y + t.Vy * dt;
                foreach (RadarTrack u in rtracks)
                {
                    if (u == t || now - u.Last > 1000 || u.Hits < 2) continue;
                    double ex = u.X - tx, ey = u.Y - ty;
                    if (ex * ex + ey * ey < 5000.0 * 5000.0) return true;
                }
                return false;
            });
            // 락온 거리 (화면의 "[ ] 54.3 km")
            double lk; long lage;
            rwr.GetLock(out lk, out lage);
            if (!double.IsNaN(lk) && lage < 1500) { lockKm = lk; lockSeen = now - lage; }
            bool lockOn = now - lockSeen < 2000 && !double.IsNaN(lockKm);

            long hold = (long)(Cfg.RadarHoldSec * 1000);
            rtracks.RemoveAll(delegate (RadarTrack t) { return now - t.Last > hold; });
            if (!posOk) return;
            // 락온 표적 방향: 평균을 내면 떨어진 두 기체 사이 엉뚱한 곳을 가리키므로, 한 대를 고르되 "이어지는" 쪽을 고름.
            //  - 락온을 새로 잡았을 때(거리가 3km 넘게 바뀜): 락온 거리와 가장 가까운 표적
            //  - 그 뒤: 거리 차이 + 지금 표시 방향에서 벗어난 각도를 같이 따져서(25° 넘게 벗어난 표적은 제외) 가장 맞는 표적
            //  - 맞는 표적이 없으면 마지막 방향을 그대로 둠
            RadarTrack locked = null;
            if (lockOn)
            {
                bool fresh = double.IsNaN(lockWAng) || double.IsNaN(lockPrevKm) || Math.Abs(lockKm - lockPrevKm) > 3;
                double bestCost = double.MaxValue, bestWa = double.NaN;
                foreach (RadarTrack t in rtracks)
                {
                    if (t.Hits < 2 || now - t.Last > 1500) continue;
                    double df = Math.Abs(t.RawKm - lockKm);
                    if (df > 1.5) continue;
                    double wa = ((t.RawAz + d.Hdg) % 360 + 360) % 360;
                    double cost;
                    if (fresh) cost = df;
                    else
                    {
                        double ad = Math.Abs(AngDelta(lockWAng, wa));
                        if (ad > 25) continue;
                        cost = df / 0.8 + ad / 12;
                    }
                    if (cost < bestCost) { bestCost = cost; bestWa = wa; locked = t; }
                }
                if (!double.IsNaN(bestWa))
                {
                    if (fresh) lockWAng = bestWa;
                    else lockWAng += AngDelta(lockWAng, bestWa) * 0.3;
                    lockWAng = ((lockWAng % 360) + 360) % 360;
                }
                lockPrevKm = lockKm;
            }
            else { lockWAng = double.NaN; lockPrevKm = double.NaN; }            lockedTrack = null;
            List<double[]> outl = new List<double[]>();
            foreach (RadarTrack t in rtracks)
            {
                if (t.Hits < 3) continue;
                double age = (now - t.Last) / 1000.0, brg, dist;
                if (age < 1.0) { brg = t.RawAz - 0; dist = t.RawKm; }
                else
                {
                    double dt = Math.Min(15, age);
                    double ex = t.X + t.Vx * dt - d.PosX, ey = t.Y + t.Vy * dt - d.PosY;
                    dist = Math.Sqrt(ex * ex + ey * ey) / 1000;
                    brg = Math.Atan2(ex, -ey) * 180 / Math.PI - d.Hdg;
                }
                if (t == locked) dist = lockKm;
                while (brg < 0) brg += 360;
                while (brg >= 360) brg -= 360;
                // 화면 표시는 부드럽게 따라감
                if (!t.DispInit) { t.DispBrg = brg; t.DispKm = dist; t.DispInit = true; }
                else
                {
                    t.DispBrg += AngDelta(t.DispBrg, brg) * (t == locked ? 0.12 : 0.18);
                    if (t.DispBrg < 0) t.DispBrg += 360; if (t.DispBrg >= 360) t.DispBrg -= 360;
                    t.DispKm += (dist - t.DispKm) * (t == locked ? 0.25 : 0.18);
                }
                outl.Add(new double[] { t.DispBrg, t.DispKm, age, t == locked ? 1 : 0 });
            }
            outl.Sort(delegate (double[] p1, double[] p2) { return p1[1].CompareTo(p2[1]); });
            if (lockOn && !double.IsNaN(lockWAng))
            {
                if (double.IsNaN(lockDispKm)) lockDispKm = lockKm; else lockDispKm += (lockKm - lockDispKm) * 0.3;
                double lb = ((lockWAng - d.Hdg) % 360 + 360) % 360;
                outl.Add(new double[] { lb, lockDispKm, 0, 1 });
            }
            else lockDispKm = double.NaN;
            d.Radar = outl;
            // TWS 확대용: 레이더 화면에서 막 잡힌 자리를 그대로 씀 (없으면 기억한 방향)
            d.LockScopeAz = double.NaN; d.LockScopeKm = double.NaN;
            if (lockOn)
            {
                if (locked != null && now - locked.Last < 1500)
                {
                    d.LockScopeAz = locked.RawAz > 180 ? locked.RawAz - 360 : locked.RawAz; d.LockScopeKm = locked.RawKm;
                }
                else if (!double.IsNaN(lockWAng) && !double.IsNaN(d.Hdg))
                {
                    double lb = ((lockWAng - d.Hdg) % 360 + 360) % 360;
                    d.LockScopeAz = lb > 180 ? lb - 360 : lb; d.LockScopeKm = lockKm;
                }
            }
        }

        // RWR 적기 방향도 부드럽게
        readonly List<MslDisp> rwrDisp = new List<MslDisp>();
        List<double> SmoothPlanes(List<double> angs)
        {
            foreach (MslDisp m in rwrDisp) m.Seen = false;
            foreach (double a in angs)
            {
                MslDisp best = null; double bd = 30;
                foreach (MslDisp m in rwrDisp) { if (m.Seen) continue; double df = Math.Abs(AngDelta(m.TAng, a)); if (df < bd) { bd = df; best = m; } }
                if (best == null) { best = new MslDisp(); best.Ang = a; rwrDisp.Add(best); }
                best.TAng = a; best.Seen = true;
            }
            rwrDisp.RemoveAll(delegate (MslDisp m) { return !m.Seen; });
            List<double> res = new List<double>();
            foreach (MslDisp m in rwrDisp)
            {
                m.Ang += AngDelta(m.Ang, m.TAng) * 0.2;
                if (m.Ang < 0) m.Ang += 360; if (m.Ang >= 360) m.Ang -= 360;
                res.Add(m.Ang);
            }
            return res;
        }

        void OnTick(object sender, EventArgs e)
        {
            try
            {
                tick++;
                HudData d = tel.Get();
                if (tick % 5 == 0)
                {
                    fgKind = ForegroundKind();
                    fgOk = !Cfg.HideWhenNotFocused || fgKind == 1 || GameUncovered();   // 설정 창이 앞에 있을 때는 미리보기를 켠 경우에만 보임
                }
                // RWR 미사일: 비행 중이고 게임 화면이 앞에 있을 때만 화면을 읽음
                Cfg.RwrMirror = false; Cfg.RwrMissile = false; Cfg.RwrPlanes = false;   // 링 위 미사일·RWR 표시는 사용자 요청으로 모두 뺌
                bool copyOn = false;   // "RWR 화면" 항목은 사용자 요청으로 삭제
                UpdateAoaLim(d, fgKind);
                UpdateGLoad(d);
                FuelShort = d.Valid && !double.IsNaN(d.RangeKm) && !double.IsNaN(d.HomeKm) && d.RangeKm < d.HomeKm;
                rwr.Active = (copyOn || Cfg.RadarTrack) && d.Valid && fgKind == 1;
                rwr.MirrorOn = copyOn; rwr.MirrorAlpha = 100; rwr.MirrorScale = 1f; rwr.NeedFind = NotchWanted();
                if (!string.IsNullOrEmpty(d.VType)) LastVType = d.VType;
                FlapSeq = FlapSets[FlapModeOf(LastVType)];
                if (FlapStage >= FlapSeq.Length) FlapStage = 0;
                rwr.RadarOn = Cfg.RadarTrack; rwr.RangeKm = Cfg.RadarRangeKm; rwr.DebugSave = false;
                rwr.SpanDeg = Cfg.SpanFor(LastVType);
                UpdateRadar(d);
                SmoothMissiles(d, NotchWanted());
                notchMsl = new List<double>(d.Missiles);
                d.RwrPlanes = SmoothPlanes(Cfg.RwrPlanes ? rwr.GetPlanes() : new List<double>());
                notchEn = d.Enemies;
                if (!Cfg.MapEnemies) d.Enemies = new List<KeyValuePair<double, double>>();
                // 지도(M)·점수판(Tab)이 열려 있거나 닫힌 지 0.8초 안이면 화면 검사 안 함 (지도의 빨간 표시를 과속 글자로 착각)
                bool mapKey = fgKind == 1 && (KeyDown(0x4D) || KeyDown(0x09));
                if (mapKey) mapClosedAt = Environment.TickCount;
                if (mapKey || Environment.TickCount - mapClosedAt < 800) ovsScreen = false;
                else if (tick % 5 == 0) ovsScreen = d.Valid && fgKind == 1 && GameSpeedRed();
                VneRow vr;
                if (!string.IsNullOrEmpty(d.VType) && vne.TryGetValue(d.VType, out vr)) { CurVneKmh = vr.Kmh; CurVneMach = vr.Mach; }
                else { CurVneKmh = string.IsNullOrEmpty(d.VType) ? 0 : FallbackVne(d.VType); CurVneMach = 0; }
                if (!d.Valid && (editing || Previewing)) { CurVneKmh = 1550; CurVneMach = 2.13; }
                // 부러지는 속도의 94%(= 게임 속도 경고가 뜨는 속도쯤)부터 경고
                bool nearVne = CurVneKmh > 0 && d.Ias >= CurVneKmh - Cfg.OvsWarnKmh;   // 부서지기 N km/h 전부터 (기본 250)
                bool ovs = d.Valid && (ovsScreen || nearVne || AlertActive("ias_kmh", d.Ias));
                OverspeedShow = editing || Previewing || ovs;
                OverspeedCrit = d.Valid && CurVneKmh > 0 && d.Ias >= CurVneKmh - Cfg.OvsCritKmh;   // 기본 100 km/h 전부터 빠르게 깜빡
                bool ovl = GameOverlayOpen(d);
                bool show = editing || Previewing || (d.Valid && fgOk && !ovl);
                if (Cfg.DebugLog && d.Valid) DebugLine(d, ovs, nearVne, ovl);
                HudData dd = ((editing || Previewing) && !d.Valid) ? HudData.Sample() : d;
                // 예시 화면도 설정을 따름 (꺼 둔 RWR 적기·미니맵 적기·미사일은 예시에서도 안 보이게)
                if (!Cfg.RwrPlanes) dd.RwrPlanes = new List<double>();
                if (!Cfg.MapEnemies) dd.Enemies = new List<KeyValuePair<double, double>>();
                if (!Cfg.RwrMissile) { dd.Missiles = new List<double>(); dd.MissileR = new List<double>(); dd.MissileAge = new List<double>(); }
                if (!Cfg.RadarTrack) dd.Radar = new List<double[]>();
                {
                    FreeLook = false;
                    bool arNeed = d.Valid && fgKind == 1 && FindItem("arF0") != null && FindItem("arF0").Cfg.Visible;
                    // 우클릭(자유시점)·마우스 조준으로 카메라를 돌려도 비행장 표시는 따라가지 않음 (사용자 요청으로 뺌)
                    bool coneOk = arNeed && Environment.TickCount - coneAt < 500;
                    CamYaw = 0;
                    CamPitch = 0;
                }
                UpdateNotch(dd, dd != d ? HudData.Sample().Missiles : notchMsl);
                {
                    // 확대 가운데: X 락온 중이고 동그라미가 보이면 동그라미 → 아니면 Z 커서 "| |" → 아니면 동그라미
                    PointF cpt, opt; long cage, oage; double lkm; long lage;
                    rwr.GetCursor(out cpt, out cage); rwr.GetCircle(out opt, out oage); rwr.GetLock(out lkm, out lage);
                    bool xLock = !double.IsNaN(lkm) && lage < 1500, curOk = cage < 1500, cirOk = oage < 1500;
                    TwsSrc = (xLock && cirOk) ? "O" : curOk ? "C" : cirOk ? "O" : "";
                    TwsCursorOn = dd.Valid && Cfg.RadarTrack && TwsSrc.Length > 0;
                    TwsCursor = TwsSrc == "O" ? opt : cpt;
                }
                TwsLockOn = false;   // TWS 확대 없앰
                foreach (HudItem it in items)
                {
                    bool want = show && it.Cfg.Visible && it.HasContent;
                    if (want && !it.Visible) { it.Show(); it.SetEditing(editing); it.KeepTop(); force = true; }
                    else if (!want && it.Visible) it.Hide();
                }
                string sig = Sig(dd) + NotchSig() + ArSig() + (FuelShort ? "|FS" + (Environment.TickCount / 50) : "") + "|L" + AoaLimState + "|" + FlapStage + AbOn + ((FreeLook || CamYaw != 0) ? "|F" + (int)(CamYaw * 4) + "," + (int)(CamPitch * 4) : "") + (TwsLockOn ? "|Z" + (Environment.TickCount / 50) : "");
                ringData = dd == d && d.Valid ? dd : null;
                if (ringItem == null) ringItem = FindItem("ring");
                ringShow = ringItem != null && ringItem.Visible && !editing;
                if (force || sig != lastSig)
                {
                    foreach (HudItem it in items) if (it.Visible) it.Render(dd);
                    lastSig = sig;
                    force = false;
                    lastMirrorSeq = rwr.MirrorSeq;
                }
                // 노치 [ ] 는 매번 하늘 속 자리로 옮김
                foreach (HudItem it in items)
                {
                    NotchItem ni = it as NotchItem; if (ni != null && ni.Visible) ni.MoveToTarget();
                    AirMarkItem am = it as AirMarkItem; if (am != null && am.Visible) am.MoveToTarget();
                }

                if (tick % 25 == 0) Restack(); // 맨 위 유지 + 작은 항목이 위
                if (tick % 250 == 0 && tel.TakeAbRates(Cfg.AbRates)) Cfg.Save();
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        // 겹쳤을 때 작은 항목이 큰 항목 위에 오도록 (편집 모드에서 겹친 항목도 잡히게)
        public void Restack()
        {
            List<HudItem> l = new List<HudItem>();
            foreach (HudItem it in items) if (it.IsHandleCreated && it.Visible) l.Add(it);
            l.Sort(delegate (HudItem a, HudItem b) { return ((long)b.Width * b.Height).CompareTo((long)a.Width * a.Height); });
            foreach (HudItem it in l) N.SetWindowPos(it.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0002 | 0x0001 | 0x0010);
        }

        // ---- 해상도 ----
        // 모든 크기·거리는 2560x1440 기준으로 정해 두고, 지금 화면 높이에 비례해 늘리고 줄임
        public const int RefW = 2560, RefH = 1440;
        public static float ResK = 1f;    // HUD 그리기 배율 (설정 "HUD 크기 맞춤"에 따라)
        public static float GameK = 1f;   // 게임 UI 배율 = 화면 높이/1440 (화면 읽기 영역 계산용, 설정과 상관없음)
        public static Rectangle Scr = new Rectangle(0, 0, RefW, RefH);
        public static Settings CfgS;
        public static float CalcResK(int screenH)
        {
            int mode = CfgS != null ? CfgS.ResMode : 0;
            if (mode == 1) return 1f;
            if (mode == 2) return CfgS.ResScale;
            return screenH / (float)RefH;
        }
        public static void UpdateRes()
        {
            Scr = Screen.PrimaryScreen.Bounds;
            GameK = Scr.Height / (float)RefH;
            ResK = CalcResK(Scr.Height);
        }
        // 설정에서 "HUD 크기 맞춤"을 바꿨을 때: 항목마다 가운데 점을 그대로 두고 크기만 바꿈
        public void ApplyResScale()
        {
            Dictionary<HudItem, PointF> ctr = new Dictionary<HudItem, PointF>();
            foreach (HudItem it in items) if (it.IsHandleCreated) ctr[it] = new PointF(it.Left + it.Width / 2f, it.Top + it.Height / 2f);
            UpdateRes();
            foreach (KeyValuePair<HudItem, PointF> kv in ctr)
            {
                HudItem it = kv.Key; Size ns = it.ExpectedSize();
                it.Size = ns;
                if (it.Cfg.X != int.MinValue && it.Cfg.Y != int.MinValue)
                {
                    it.Cfg.X = (int)Math.Round(kv.Value.X - ns.Width / 2f); it.Cfg.Y = (int)Math.Round(kv.Value.Y - ns.Height / 2f);
                }
                Place(it);
            }
            Cfg.Save();
            force = true;
        }
        // 2560x1440 기준 게임 화면 영역 → 지금 화면 좌표. 왼쪽 절반은 왼쪽 끝 기준, 오른쪽 절반은 오른쪽 끝 기준, 위아래는 가운데 기준
        public static Rectangle MapRef(int x, int y, int w, int h)
        {
            float k = GameK;
            float px = x < RefW / 2 ? x * k : Scr.Width - (RefW - x) * k;
            float py = Scr.Height / 2f + (y - RefH / 2f) * k;
            return new Rectangle(Scr.X + (int)Math.Round(px), Scr.Y + (int)Math.Round(py), Math.Max(1, (int)Math.Round(w * k)), Math.Max(1, (int)Math.Round(h * k)));
        }
        // 기준 영역을 지금 화면에서 찍어서 기준 크기(w x h)로 g 에 그림. 2560x1440 이면 그대로 복사
        public static void CopyRef(Graphics g, int x, int y, int w, int h)
        {
            Rectangle r = MapRef(x, y, w, h);
            if (r.Width == w && r.Height == h) { g.CopyFromScreen(r.X, r.Y, 0, 0, new Size(w, h)); return; }
            using (Bitmap t = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb))
            {
                using (Graphics tg = Graphics.FromImage(t)) tg.CopyFromScreen(r.X, r.Y, 0, 0, r.Size);
                InterpolationMode im = g.InterpolationMode; PixelOffsetMode pm = g.PixelOffsetMode;
                // 작은 화면을 늘릴 때는 가장 가까운 점으로 (번지게 늘리면 1px 격자선이 밝기 200 아래로 떨어져 레이더 화면을 못 알아봄)
                g.InterpolationMode = r.Width < w ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(t, new Rectangle(0, 0, w, h));
                g.InterpolationMode = im; g.PixelOffsetMode = pm;
            }
        }
        // 저장한 위치가 다른 해상도(ow x oh) 것이면 항목 가운데 점을 화면 비율로 옮김 (예전 설정은 2560x1440 에서 저장한 것으로 봄)
        // 항목 크기도 화면 높이에 비례해 바뀌므로, 왼쪽 위가 아니라 가운데를 옮겨야 제자리
        void MigrateLayout(int ow, int oh)
        {
            int nw = Scr.Width, nh = Scr.Height;
            if (ow != nw || oh != nh)
            {
                double rx = (double)nw / ow, ry = (double)nh / oh, kOld = CalcResK(oh);
                HashSet<ItemCfg> done = new HashSet<ItemCfg>();
                foreach (HudItem it in items)
                {
                    ItemCfg c = it.Cfg;
                    if (c == null || c.X == int.MinValue || c.Y == int.MinValue || done.Contains(c)) continue;
                    done.Add(c);
                    Size ns = it.ExpectedSize();   // 새 해상도 크기
                    double ow2 = (ns.Width - 16) * kOld / ResK + 16, oh2 = (ns.Height - 16) * kOld / ResK + 16;   // 예전 해상도에서의 크기
                    double cx = (c.X - Scr.X + ow2 / 2) * rx, cy = (c.Y - Scr.Y + oh2 / 2) * ry;
                    c.X = Scr.X + (int)Math.Round(cx - ns.Width / 2.0); c.Y = Scr.Y + (int)Math.Round(cy - ns.Height / 2.0);
                }
                foreach (KeyValuePair<string, ItemCfg> kv in Cfg.Items)   // 지금 없는 항목(예전 설정)은 왼쪽 위만 비율로
                {
                    ItemCfg c = kv.Value;
                    if (done.Contains(c)) continue;
                    if (c.X != int.MinValue) c.X = Scr.X + (int)Math.Round((c.X - Scr.X) * rx);
                    if (c.Y != int.MinValue) c.Y = Scr.Y + (int)Math.Round((c.Y - Scr.Y) * ry);
                }
            }
            bool changed = Cfg.LayoutW != nw || Cfg.LayoutH != nh;
            Cfg.LayoutW = nw; Cfg.LayoutH = nh;
            if (changed) Cfg.Save();
        }
        // 켜져 있는 동안 해상도가 바뀌면: 배율 다시 계산 → 위치 옮김 → 다시 놓고 그림
        void OnResChanged()
        {
            Rectangle nb = Screen.PrimaryScreen.Bounds;
            if (nb == Scr) return;
            int ow = Scr.Width, oh = Scr.Height;
            UpdateRes();
            MigrateLayout(ow, oh);
            // 창 크기를 먼저 새 크기로 맞춰 둠 (링처럼 가운데를 지키는 항목이 다시 그릴 때 한 번 더 밀리지 않게)
            foreach (HudItem it in items) { if (it.IsHandleCreated) it.Size = it.ExpectedSize(); Place(it); }
            if (grid != null && grid.Visible) UpdateGrid();
            force = true;
        }
        void BeginInvokeUi(Action a)
        {
            foreach (HudItem it in items) if (it.IsHandleCreated) { it.BeginInvoke(a); return; }
            a();
        }

        GridOverlay grid;
        // 편집 모드이고 "격자 보기"를 켰으면 격자를 깔고, 아니면 숨김. 항목들은 그 위로
        public void UpdateGrid()
        {
            if (editing && Cfg.EditGrid)
            {
                if (grid == null) grid = new GridOverlay();
                if (!grid.Visible) grid.Show();
                grid.Draw(Cfg.GridPx);
                N.SetWindowPos(grid.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0002 | 0x0001 | 0x0010);
                Restack();
            }
            else if (grid != null && grid.Visible) grid.Hide();
        }
        public int SnapX(int x) { Rectangle b = Screen.PrimaryScreen.Bounds; int o = b.X + b.Width / 2, s = Math.Max(5, Cfg.GridPx); return o + (int)Math.Round((x - o) / (double)s) * s; }
        public int SnapY(int y) { Rectangle b = Screen.PrimaryScreen.Bounds; int o = b.Y + b.Height / 2, s = Math.Max(5, Cfg.GridPx); return o + (int)Math.Round((y - o) / (double)s) * s; }

        public void ToggleEdit()
        {
            editing = !editing;
            foreach (HudItem it in items) if (it.IsHandleCreated) it.SetEditing(editing);
            UpdateGrid();
            Restack();
            miEdit.Checked = editing;
            force = true;
            if (form != null && form.Visible) form.RefreshAll();
            if (editing)
                tray.ShowBalloonTip(4000, "편집 모드",
                    "항목을 마우스로 끌어서 옮기세요.\n항목 오른쪽 클릭 : 색 · 크기 · 숨기기\n끝내려면 " + Cfg.Hotkey + " 를 다시 누르세요.", ToolTipIcon.Info);
        }

        public static Image Swatch(Color c)
        {
            Bitmap b = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(c);
                g.DrawRectangle(Pens.Gray, 0, 0, 15, 15);
            }
            return b;
        }

        public static bool PickColor(Color init, out Color c)
        {
            using (ColorDialog cd = new ColorDialog())
            {
                cd.Color = init;
                cd.FullOpen = true;
                if (cd.ShowDialog() == DialogResult.OK) { c = cd.Color; return true; }
            }
            c = Color.Empty;
            return false;
        }

        public void SetAllColor(Color c)
        {
            Cfg.Color = c;
            foreach (HudItem it in items) it.Cfg.Col = null; // 전체 색을 고르면 항목별 색도 모두 같이 바뀜
            Save();
        }

        void AddColorItems(ToolStripMenuItem parent, Action<Color> apply, Func<Color> current)
        {
            AddColorItems(parent.DropDownItems, apply, current);
        }

        public static void AddColorItems(ToolStripItemCollection list, Action<Color> apply, Func<Color> current)
        {
            for (int i = 0; i < PalNames.Length; i++)
            {
                Color c = PalColors[i];
                list.Add(new ToolStripMenuItem(PalNames[i], Swatch(c), delegate { apply(c); }));
            }
            list.Add(new ToolStripMenuItem("직접 고르기…", null, delegate
            {
                Color c;
                if (PickColor(current(), out c)) apply(c);
            }));
        }

        Icon MakeIcon()
        {
            try { Icon ei = Icon.ExtractAssociatedIcon(Application.ExecutablePath); if (ei != null) return ei; } catch { }   // 실행 파일에 넣은 WT_HUD.ico
            using (Bitmap b = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (SolidBrush bg = new SolidBrush(Color.FromArgb(30, 40, 30))) g.FillEllipse(bg, 1, 1, 30, 30);
                    using (Pen p = new Pen(Color.FromArgb(60, 255, 110), 3))
                    {
                        g.DrawEllipse(p, 9, 9, 14, 14);
                        g.DrawLine(p, 2, 16, 9, 16);
                        g.DrawLine(p, 23, 16, 30, 16);
                        g.DrawLine(p, 16, 9, 16, 3);
                    }
                }
                return Icon.FromHandle(b.GetHicon());
            }
        }

        void BuildTray()
        {
            AppIcon = MakeIcon();
            tray.Icon = AppIcon;
            tray.Text = "WT HUD";
            ContextMenuStrip m = new ContextMenuStrip();
            ToolStripMenuItem miOpen = new ToolStripMenuItem("설정 창 열기", null, delegate { ShowControl(); });
            miOpen.Font = new Font(miOpen.Font, FontStyle.Bold);
            m.Items.Add(miOpen);
            miEdit = new ToolStripMenuItem("편집 모드 (" + Cfg.Hotkey + ")", null, delegate { ToggleEdit(); });
            m.Items.Add(miEdit);

            ToolStripMenuItem col = new ToolStripMenuItem("전체 색 바꾸기");
            AddColorItems(col, SetAllColor, delegate { return Cfg.Color; });
            m.Items.Add(col);

            miSize = new ToolStripMenuItem("전체 크기");
            foreach (float f in new float[] { 0.8f, 1f, 1.25f, 1.5f, 2f })
            {
                float ff = f;
                ToolStripMenuItem mi = new ToolStripMenuItem((int)Math.Round(f * 100) + " %", null, delegate { Cfg.Scale = ff; Save(); });
                mi.Tag = ff;
                miSize.DropDownItems.Add(mi);
            }
            m.Items.Add(miSize);

            m.Items.Add(new ToolStripMenuItem("숨긴 항목 다시 보이기", null, delegate
            {
                foreach (HudItem it in items) it.Cfg.Visible = true;
                Save();
            }));
            m.Items.Add(new ToolStripMenuItem("위치·크기 처음대로", null, delegate { ResetLayout(); }));
            miHideFg = new ToolStripMenuItem("게임 화면이 아닐 때 숨기기", null, delegate
            {
                Cfg.HideWhenNotFocused = !Cfg.HideWhenNotFocused;
                miHideFg.Checked = Cfg.HideWhenNotFocused;
                Save();
            });
            miHideFg.Checked = Cfg.HideWhenNotFocused;
            m.Items.Add(miHideFg);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(new ToolStripMenuItem("끝내기", null, delegate { Quit(); }));
            m.Opening += delegate
            {
                foreach (ToolStripItem x in miSize.DropDownItems)
                {
                    ToolStripMenuItem mi = x as ToolStripMenuItem;
                    if (mi != null) mi.Checked = Math.Abs((float)mi.Tag - Cfg.Scale) < 0.01f;
                }
            };
            tray.ContextMenuStrip = m;
            tray.DoubleClick += delegate { ShowControl(); };
            tray.Visible = true;
        }

        public void ShowItemMenu(HudItem it)
        {
            ContextMenuStrip m = new ContextMenuStrip();
            ToolStripMenuItem head = new ToolStripMenuItem(it.Title);
            head.Enabled = false;
            m.Items.Add(head);

            ToolStripMenuItem col = new ToolStripMenuItem("이 항목 색");
            AddColorItems(col, delegate (Color c) { it.Cfg.Col = c; Save(); }, delegate { return ColorOf(it); });
            col.DropDownItems.Add(new ToolStripMenuItem("전체 색 따르기", null, delegate { it.Cfg.Col = null; Save(); }));
            m.Items.Add(col);

            ToolStripMenuItem sz = new ToolStripMenuItem("이 항목 크기");
            foreach (float f in new float[] { 0.8f, 1f, 1.25f, 1.5f, 2f })
            {
                float ff = f;
                ToolStripMenuItem mi = new ToolStripMenuItem((int)Math.Round(f * 100) + " %", null, delegate { it.Cfg.Scale = ff; Save(); });
                mi.Checked = Math.Abs(it.Cfg.Scale - f) < 0.01f;
                sz.DropDownItems.Add(mi);
            }
            m.Items.Add(sz);
            m.Items.Add(new ToolStripMenuItem("크기·길이 처음대로", null, delegate { it.Cfg.Scale = 1f; it.Cfg.SX = 1f; it.Cfg.SY = 1f; Save(); }));
            if (it.IsGauge)
            {
                ToolStripMenuItem dir = new ToolStripMenuItem("막대 방향");
                ToolStripMenuItem hz = new ToolStripMenuItem("가로", null, delegate { it.Cfg.Vertical = false; Save(); });
                ToolStripMenuItem vt = new ToolStripMenuItem("세로", null, delegate { it.Cfg.Vertical = true; Save(); });
                hz.Checked = !it.Cfg.Vertical; vt.Checked = it.Cfg.Vertical;
                dir.DropDownItems.Add(hz); dir.DropDownItems.Add(vt);
                m.Items.Add(dir);
            }
            m.Items.Add(new ToolStripMenuItem("숨기기", null, delegate { it.Cfg.Visible = false; Save(); }));
            m.Show(Cursor.Position);
        }

        public void Quit()
        {
            timer.Stop();
            if (grid != null) { grid.Close(); grid = null; }
            tel.TakeAbRates(Cfg.AbRates);
            Cfg.Save();
            tray.Visible = false;
            if (form != null && !form.IsDisposed) { form.AllowClose = true; form.Close(); }
            foreach (HudItem it in items) it.Close();
            ExitThread();
        }
    }

    // ---------------- 설정 창 ----------------
    // 기체별 최대 속도 표 (날개가 부러지는 지시속도·마하). 기체별_최대속도.csv에 저장
    class VneForm : Form
    {
        readonly App app;
        readonly DataGridView grid = new DataGridView();
        bool loading;

        public VneForm(App a)
        {
            app = a;
            Text = "기체 파괴 속도 (이 속도를 넘으면 기체가 부서짐)";
            Font = new Font("Malgun Gothic", 10f);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(760, 820);
            Icon = a.AppIcon;
            Label info = new Label();
            info.Text = "기체 파괴 지시속도(km/h)입니다. 이 값의 94%쯤(게임 속도 경고가 뜨는 곳)부터 조준점 아래에 지금 속도와 이 값을 빨갛게 보여 줍니다.\n처음 값 = 게임 경고 속도(WTRTI 비행 자료) × 1.063 (라팔 1458 → 약 1550). 상황마다 달라서 대략적인 값이니, 칸을 눌러 고치면 바로 저장됩니다.";
            info.SetBounds(12, 8, 736, 44);
            grid.SetBounds(12, 56, 736, 708);
            grid.AllowUserToAddRows = true;
            grid.AllowUserToDeleteRows = true;
            grid.RowHeadersWidth = 28;
            grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            grid.Columns.Add("id", "기체 ID (게임 정보)");
            grid.Columns.Add("name", "이름");
            grid.Columns.Add("kmh", "기체 파괴 속도 km/h");
            grid.Columns[0].Width = 250; grid.Columns[1].Width = 260; grid.Columns[2].Width = 160;
            Button addCur = new Button(); addCur.Text = "지금 타는 기체 줄로 가기 / 추가";
            addCur.SetBounds(12, 774, 300, 34);
            Button close = new Button(); close.Text = "닫기";
            close.SetBounds(648, 774, 100, 34);
            Controls.AddRange(new Control[] { info, grid, addCur, close });
            close.Click += delegate { Close(); };
            addCur.Click += delegate
            {
                string vt = app.Current.VType;
                if (string.IsNullOrEmpty(vt)) { MessageBox.Show(this, "지금 기체 정보를 못 받았습니다. 비행 중이거나 격납고에서 기체를 고른 뒤 눌러 주세요.", Text); return; }
                foreach (DataGridViewRow r in grid.Rows)
                    if (!r.IsNewRow && Convert.ToString(r.Cells[0].Value) == vt) { grid.CurrentCell = r.Cells[2]; return; }
                loading = true;
                int i = grid.Rows.Add(vt, vt, "");
                loading = false;
                grid.CurrentCell = grid.Rows[i].Cells[2];
                SaveNow();
            };
            grid.CellEndEdit += delegate { if (!loading) SaveNow(); };
            grid.UserDeletedRow += delegate { if (!loading) SaveNow(); };
            loading = true;
            foreach (KeyValuePair<string, App.VneRow> kv in app.VneRows())
                grid.Rows.Add(kv.Key, kv.Value.Name, kv.Value.Kmh > 0 ? kv.Value.Kmh.ToString(CultureInfo.InvariantCulture) : "");
            loading = false;
        }

        void SaveNow()
        {
            List<App.VneRow> rows = new List<App.VneRow>();
            foreach (DataGridViewRow r in grid.Rows)
            {
                if (r.IsNewRow) continue;
                string id = Convert.ToString(r.Cells[0].Value).Trim();
                if (id.Length == 0) continue;
                App.VneRow v = new App.VneRow();
                v.Id = id; v.Name = Convert.ToString(r.Cells[1].Value).Trim();
                double x;
                v.Kmh = double.TryParse(Convert.ToString(r.Cells[2].Value), NumberStyles.Float, CultureInfo.InvariantCulture, out x) ? x : 0;
                rows.Add(v);
            }
            app.SaveVne(rows);
        }
    }

    // 어두운 색 가로 막대: 마우스로 끌거나 눌러서 값 바꿈 (휠·화살표 키도 됨)
    class DarkSlider : Control
    {
        readonly int min, max; int val;
        readonly Color track, fill;
        bool drag;
        public event EventHandler ValueChanged, DragDone;
        public DarkSlider(int mn, int mx, int v, Color trackColor, Color fillColor)
        {
            min = mn; max = mx; val = Math.Max(mn, Math.Min(mx, v)); track = trackColor; fill = fillColor;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Cursor = Cursors.Hand; TabStop = true;
        }
        public int Value
        {
            get { return val; }
            set { int v = Math.Max(min, Math.Min(max, value)); if (v == val) return; val = v; Invalidate(); if (ValueChanged != null) ValueChanged(this, EventArgs.Empty); }
        }
        float X0 { get { return 9; } }
        float X1 { get { return Width - 9; } }
        void SetFromX(int x) { Value = min + (int)Math.Round((x - X0) / Math.Max(1f, X1 - X0) * (max - min)); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button != MouseButtons.Left) return; Focus(); drag = true; Capture = true; SetFromX(e.X); }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (drag) SetFromX(e.X); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (!drag) return; drag = false; Capture = false; if (DragDone != null) DragDone(this, EventArgs.Empty); }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Value += e.Delta > 0 ? 5 : -5; if (DragDone != null) DragDone(this, EventArgs.Empty); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Left) { Value -= 5; if (DragDone != null) DragDone(this, EventArgs.Empty); }
            else if (e.KeyCode == Keys.Right) { Value += 5; if (DragDone != null) DragDone(this, EventArgs.Empty); }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cy = Height / 2f, t = (val - min) / (float)(max - min), x = X0 + (X1 - X0) * t;
            using (Pen p = new Pen(track, 4f)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawLine(p, X0, cy, X1, cy); }
            using (Pen p = new Pen(fill, 4f)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawLine(p, X0, cy, x, cy); }
            using (SolidBrush b = new SolidBrush(drag ? Color.White : Color.FromArgb(230, 235, 240))) g.FillEllipse(b, x - 7, cy - 7, 14, 14);
            using (Pen p = new Pen(fill, 2f)) g.DrawEllipse(p, x - 7, cy - 7, 14, 14);
        }
    }

    class ControlForm : Form    {
        readonly App app;
        readonly DataGridView grid = new DataGridView();
        readonly Label selLabel = new Label(), status = new Label(), help = new Label();
        readonly Button bgColor = new Button(), selColor = new Button(), allColor = new Button(), resetBtn = new Button(), hideBtn = new Button(), quitBtn = new Button(), centerRing = new Button();
        readonly ComboBox selSize = new ComboBox(), allSize = new ComboBox(), backdrop = new ComboBox(), outline = new ComboBox(), textSize = new ComboBox(), fontBox = new ComboBox(), ringSize = new ComboBox(), nearBox = new ComboBox(), farBox = new ComboBox();
        static readonly int[] RingValues = { 150, 200, 260, 320, 400, 500, 650, 791, 900, 1000 };
        static readonly double[] NearValues = { 2, 3, 5, 8, 10 };
        static readonly double[] FarValues = { 10, 15, 20, 30 };
        static readonly float[] TxValues = { 0.8f, 0.9f, 1f, 1.15f, 1.3f, 1.5f, 1.75f, 2f };
        const string FontSep = "──── 아래는 한글이 없는 글꼴 ────";
        static readonly string[] OlNames = { "없음", "얇게", "보통", "굵게", "아주 굵게" };
        static readonly float[] OlValues = { 0f, 0.5f, 1f, 1.6f, 2.4f };
        readonly CheckBox editBtn = new CheckBox(), hideFg = new CheckBox(), openStart = new CheckBox(), rwrMsl = new CheckBox(), previewBtn = new CheckBox(), rwrPl = new CheckBox(), mapEn = new CheckBox(), radTr = new CheckBox();
        readonly ComboBox radRange = new ComboBox();
        static readonly double[] RadarRanges = { 10, 15, 20, 30, 37, 40, 50, 60, 74, 80, 100, 111, 120, 148, 150, 160 };
        readonly System.Windows.Forms.Timer stTimer = new System.Windows.Forms.Timer();
        static readonly float[] Sizes = { 0.6f, 0.8f, 1f, 1.25f, 1.5f, 2f, 2.5f };
        static readonly string[] BdNames = { "없음", "옅게", "보통", "진하게" };
        static readonly int[] BdValues = { 0, 80, 130, 180 };
        static readonly int[] OpValues = { 100, 90, 80, 70, 60, 50, 40, 30 };
        readonly Panel allSwatch = new Panel();
        readonly ComboBox opacityBox = new ComboBox();
        const int CName = 0, CText = 1, CGfx = 2, CNow = 3, CAlert = 4, CMode = 5, CLimit = 6;
        bool syncing;
        HudItem sel;
        public bool AllowClose;
        // 테두리가 없어도 창 그림자가 보이게
        protected override CreateParams CreateParams { get { CreateParams cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; } }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen p = new Pen(CLine)) e.Graphics.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
        }

        public ControlForm(App a)
        {
            app = a;
            Text = "WT HUD 설정";
            Font = new Font("Malgun Gothic", 10f);
            FormBorderStyle = FormBorderStyle.None;   // 테두리 없는 창: 맨 위 줄을 끌어서 옮김
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1060, 720);
            Icon = a.AppIcon;
            BackColor = CBg; ForeColor = CFg; DoubleBuffered = true;

            // ---- 맨 위: 이름 · 지금 상태 · 편집 모드 · 미리보기 ----
            Panel top = new Panel(); top.SetBounds(0, 0, 1060, 60); top.BackColor = CBg;
            top.Paint += delegate (object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush b = new SolidBrush(CAccent)) e.Graphics.FillEllipse(b, 22, 24, 12, 12);
                using (Pen p = new Pen(CLine)) e.Graphics.DrawLine(p, 0, 59, 1060, 59);
            };
            Label title = new Label(); title.Text = "WT HUD"; title.Font = new Font("Malgun Gothic", 13f, FontStyle.Bold);
            title.SetBounds(42, 15, 100, 30); title.ForeColor = Color.White;
            status.SetBounds(146, 18, 360, 26); status.TextAlign = ContentAlignment.MiddleLeft;
            status.Font = new Font("Malgun Gothic", 9.5f);
            Dark(editBtn, true); editBtn.Appearance = Appearance.Button; editBtn.TextAlign = ContentAlignment.MiddleCenter;
            editBtn.SetBounds(640, 12, 196, 36);
            Dark(previewBtn, true); previewBtn.Appearance = Appearance.Button; previewBtn.TextAlign = ContentAlignment.MiddleCenter;
            previewBtn.SetBounds(844, 12, 124, 36);
            Button minB = new Button(), xB = new Button();
            foreach (Button tb in new Button[] { minB, xB })
            {
                tb.FlatStyle = FlatStyle.Flat; tb.FlatAppearance.BorderSize = 0; tb.BackColor = CBg; tb.ForeColor = CSub;
                tb.FlatAppearance.MouseDownBackColor = CSel; tb.Font = new Font("Segoe UI", 11f); tb.Cursor = Cursors.Hand; tb.TabStop = false;
            }
            minB.Text = "─"; minB.SetBounds(980, 13, 36, 34); minB.FlatAppearance.MouseOverBackColor = CHover;
            xB.Text = "✕"; xB.SetBounds(1018, 13, 36, 34); xB.FlatAppearance.MouseOverBackColor = Color.FromArgb(200, 50, 50);
            minB.Click += delegate { WindowState = FormWindowState.Minimized; };
            xB.Click += delegate { Close(); };
            // 맨 위 줄(이름·상태 글자 포함)을 잡고 끌면 창이 움직임
            MouseEventHandler drag = delegate (object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                N.ReleaseCapture(); N.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
            };
            top.MouseDown += drag; title.MouseDown += drag; status.MouseDown += drag;
            top.Controls.AddRange(new Control[] { title, status, editBtn, previewBtn, minB, xB });

            // ---- 왼쪽 메뉴 ----
            Panel nav = new Panel(); nav.SetBounds(0, 60, 180, 600); nav.BackColor = CBg;
            nav.Paint += delegate (object s, PaintEventArgs e) { using (Pen p = new Pen(CLine)) e.Graphics.DrawLine(p, 179, 0, 179, 600); };
            string[] navNames = { "표시 항목", "모양", "적기 링·레이더", "경고", "기타" };
            for (int i = 0; i < navNames.Length; i++)
            {
                Button nb = new Button(); nb.Text = "   " + navNames[i];
                nb.SetBounds(10, 14 + i * 44, 160, 38);
                nb.FlatStyle = FlatStyle.Flat; nb.FlatAppearance.BorderSize = 0;
                nb.FlatAppearance.MouseOverBackColor = CHover; nb.FlatAppearance.MouseDownBackColor = CSel;
                nb.TextAlign = ContentAlignment.MiddleLeft; nb.Cursor = Cursors.Hand;
                int pi = i; nb.Click += delegate { ShowPage(pi); };
                navBtns.Add(nb); nav.Controls.Add(nb);
            }

            // ---- 가운데: 페이지 5개 ----
            for (int i = 0; i < 5; i++)
            {
                Panel pg = new Panel(); pg.SetBounds(181, 61, 879, 599); pg.BackColor = CBg; pg.Visible = false;
                pages.Add(pg);
            }

            // 1) 표시 항목
            Panel p1 = pages[0];
            p1.Controls.Add(PageTitle("표시 항목", "HUD에 보일 값을 고릅니다 · 글자 = 오른쪽 아래 목록 한 줄, 그림 = 눈금·링"));
            search.SetBounds(20, 74, 420, 30); search.BackColor = CField; search.ForeColor = CFg; search.BorderStyle = BorderStyle.FixedSingle;
            search.TextChanged += delegate { ApplyFilter(); };
            Dark(onlyOn, false); onlyOn.Appearance = Appearance.Button; onlyOn.TextAlign = ContentAlignment.MiddleCenter;
            onlyOn.Text = "켜진 것만 보기"; onlyOn.SetBounds(452, 72, 150, 34);
            onlyOn.CheckedChanged += delegate { ApplyFilter(); };
            grid.SetBounds(20, 116, 839, 400);
            grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.AllowUserToResizeRows = false;
            grid.AllowUserToOrderColumns = false; grid.AllowUserToResizeColumns = false;
            grid.RowHeadersVisible = false;
            grid.MultiSelect = false;
            grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            grid.EditMode = DataGridViewEditMode.EditOnEnter;
            grid.BackgroundColor = CBg; grid.GridColor = CLine2;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = CBg;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = CMuted;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = CBg;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Malgun Gothic", 9f);
            grid.DefaultCellStyle.BackColor = CPanel; grid.DefaultCellStyle.ForeColor = CFg;
            grid.DefaultCellStyle.SelectionBackColor = CSel; grid.DefaultCellStyle.SelectionForeColor = Color.White;
            grid.DefaultCellStyle.Padding = new Padding(8, 0, 6, 0);
            grid.RowTemplate.Height = 32;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersHeight = 30;
            typeof(DataGridView).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(grid, true, null);
            AddCol(new DataGridViewTextBoxColumn(), "항목", 330, true);
            AddCol(new DataGridViewCheckBoxColumn(), "글자", 70, true);
            AddCol(new DataGridViewCheckBoxColumn(), "그림", 70, true);
            AddCol(new DataGridViewTextBoxColumn(), "지금 값", 120, true);
            AddCol(new DataGridViewCheckBoxColumn(), "경고", 64, true);
            DataGridViewComboBoxColumn mc = new DataGridViewComboBoxColumn();
            mc.Items.AddRange("이상", "이하");
            mc.DisplayStyle = DataGridViewComboBoxDisplayStyle.Nothing;
            mc.FlatStyle = FlatStyle.Flat;
            AddCol(mc, "조건", 76, false);
            AddCol(new DataGridViewTextBoxColumn(), "기준값", 92, false);
            foreach (DataGridViewColumn c in grid.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
            for (int ci = CText; ci <= CAlert; ci++) if (ci != CNow) grid.Columns[ci].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.Columns[CNow].DefaultCellStyle.ForeColor = CSub;
            grid.Columns[CNow].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            grid.Columns[CNow].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            grid.Columns[CLimit].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

            // 묶음별로 (묶음 이름 줄 + 그 묶음 항목들)
            foreach (string[] grp in Groups)
            {
                int hi = grid.Rows.Add();
                DataGridViewRow hr = grid.Rows[hi];
                hr.Tag = grp[0];
                for (int ci = 0; ci < grid.Columns.Count; ci++) { Blank(hr, ci); hr.Cells[ci].Style.BackColor = CBg; hr.Cells[ci].Style.SelectionBackColor = CBg; }
                hr.Cells[CName].Value = grp[0];
                hr.DefaultCellStyle.BackColor = CBg; hr.DefaultCellStyle.SelectionBackColor = CBg;
                hr.DefaultCellStyle.ForeColor = CAccentText; hr.DefaultCellStyle.SelectionForeColor = CAccentText;
                hr.DefaultCellStyle.Font = new Font("Malgun Gothic", 9f, FontStyle.Bold);
                hr.Height = 34;
                for (int k = 1; k < grp.Length; k++)
                {
                    IndDef x = Inds.Find(grp[k]);
                    if (x == null) continue;
                    AddIndRow(x);
                }
            }
            foreach (IndDef x in Inds.All) if (!InGroups(x.Id)) AddIndRow(x);   // 묶음에 없는 새 항목은 맨 아래

            grid.CellPainting += PaintSwitch;
            grid.CellMouseDown += delegate (object s, DataGridViewCellMouseEventArgs e)
            {
                bool onKey = e.RowIndex >= 0 && e.ColumnIndex >= 0 && IsKeyCell(grid.Rows[e.RowIndex], e.ColumnIndex);
                if (keyCap != null)
                {
                    if (e.Button == MouseButtons.XButton1) SetKey(Keys.XButton1);
                    else if (e.Button == MouseButtons.XButton2) SetKey(Keys.XButton2);
                    else if (e.Button == MouseButtons.Middle) SetKey(Keys.MButton);
                    else CancelKey();
                }
                else if (onKey && e.Button == MouseButtons.Left) { keyCap = ((IndDef)grid.Rows[e.RowIndex].Tag).Id; grid.Focus(); grid.Invalidate(); }
            };
            grid.Leave += delegate { CancelKey(); };
            grid.CellFormatting += delegate (object s, DataGridViewCellFormattingEventArgs e)
            {
                if (e.RowIndex < 0 || (e.ColumnIndex != CMode && e.ColumnIndex != CLimit)) return;
                IndDef x = grid.Rows[e.RowIndex].Tag as IndDef;
                if (x == null || !x.TextOk) return;
                e.CellStyle.ForeColor = app.Ind(x.Id).Alert ? CFg : Color.FromArgb(68, 75, 84);   // 경고 꺼진 줄은 흐리게
            };
            grid.ShowCellToolTips = false;
            ToolTip tip = new ToolTip(); tip.OwnerDraw = true; tip.UseAnimation = false; tip.UseFading = false;
            Font tipFont = new Font("Malgun Gothic", 9.5f);
            tip.Popup += delegate (object s, PopupEventArgs e)
            {
                string cur = tipText ?? "";
                Size ts = TextRenderer.MeasureText(cur, tipFont, new Size(460, 1000), TextFormatFlags.WordBreak);
                e.ToolTipSize = new Size(ts.Width + 24, ts.Height + 18);
            };
            tip.Draw += delegate (object s, DrawToolTipEventArgs e)
            {
                using (SolidBrush bg = new SolidBrush(CPanel)) e.Graphics.FillRectangle(bg, e.Bounds);
                using (Pen pn = new Pen(CAccentText)) e.Graphics.DrawRectangle(pn, 0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
                TextRenderer.DrawText(e.Graphics, tipText ?? "", tipFont, new Rectangle(12, 9, e.Bounds.Width - 24, e.Bounds.Height - 18), CFg, TextFormatFlags.WordBreak);
            };
            // 휠을 돌리는 동안은 설명을 안 띄움 (설명 창이 겹치면 글자가 깨짐). 마우스를 다시 움직이면 그때 띄움
            bool tipQuiet = false; Point quietAt = Point.Empty;
            Action<int, int> showTip = delegate (int ri, int ci)
            {
                if (tipQuiet || ri < 0 || ci != CName) return;
                IndDef x = grid.Rows[ri].Tag as IndDef;
                string t = x == null ? null : Inds.Desc(x.Id);
                if (t == null) return;
                tipText = t;
                Rectangle rc = grid.GetCellDisplayRectangle(ci, ri, false);
                tip.Show(t, grid, rc.Left + 24, rc.Bottom + 2, 60000);
            };
            grid.CellMouseEnter += delegate (object s, DataGridViewCellEventArgs e) { showTip(e.RowIndex, e.ColumnIndex); };
            grid.CellMouseLeave += delegate (object s, DataGridViewCellEventArgs e) { if (e.ColumnIndex == CName) { tip.Hide(grid); tipText = null; } };
            grid.Scroll += delegate { tip.Hide(grid); tipText = null; grid.Invalidate(); };
            grid.MouseWheel += delegate { tip.Hide(grid); tipText = null; tipQuiet = true; quietAt = Cursor.Position; grid.Invalidate(); };
            grid.MouseMove += delegate (object s, MouseEventArgs e)
            {
                if (!tipQuiet || Cursor.Position == quietAt) return;
                tipQuiet = false;
                DataGridView.HitTestInfo h = grid.HitTest(e.X, e.Y);
                showTip(h.RowIndex, h.ColumnIndex);
            };
            grid.CellMouseClick += delegate (object s, DataGridViewCellMouseEventArgs e)
            {
                if (e.RowIndex < 0 || e.Button != MouseButtons.Left) return;
                DataGridViewRow row = grid.Rows[e.RowIndex];
                if (!(row.Tag is IndDef) || !IsCheck(row, e.ColumnIndex)) return;
                object v = row.Cells[e.ColumnIndex].Value;
                row.Cells[e.ColumnIndex].Value = !(v is bool && (bool)v);   // 스위치 켜고 끄기 → OnCell
            };
            grid.EditingControlShowing += delegate (object s, DataGridViewEditingControlShowingEventArgs e)
            {
                e.Control.BackColor = CField; e.Control.ForeColor = CFg;
            };

            help.Text = "경고: 경고 스위치를 켜고 조건·기준값을 넣으면, 값이 넘어갈 때 빨간색으로 깜박입니다.";
            help.SetBounds(20, 524, 839, 24);
            help.ForeColor = CMuted;
            selLabel.SetBounds(20, 556, 300, 34);
            selLabel.TextAlign = ContentAlignment.MiddleLeft; selLabel.ForeColor = CSub;
            Dark(selColor, false); selColor.SetBounds(330, 556, 150, 34);
            selColor.Text = "이 항목 색";
            selColor.TextImageRelation = TextImageRelation.ImageBeforeText;
            Dark(selSize); selSize.SetBounds(490, 560, 130, 30);
            selSize.DropDownStyle = ComboBoxStyle.DropDownList;
            Button orderBtn = new Button(); Dark(orderBtn, false); orderBtn.Text = "글자 그룹·순서"; orderBtn.SetBounds(614, 72, 170, 34);
            orderBtn.Click += delegate { ShowTextOrder(); };
            p1.Controls.AddRange(new Control[] { search, onlyOn, orderBtn, grid, help, selLabel, selColor, selSize });

            // 2) 모양
            Panel p2 = pages[1];
            p2.Controls.Add(PageTitle("모양", "HUD 전체의 색 · 크기 · 글꼴 · 배경"));
            Dark(allColor, false); allColor.Text = "색 고르기"; allColor.SetBounds(200, 82, 160, 34);
            allSwatch.SetBounds(370, 84, 30, 30); allSwatch.BorderStyle = BorderStyle.FixedSingle; allSwatch.BackColor = app.Cfg.Color;
            Dark(opacityBox); opacityBox.DropDownStyle = ComboBoxStyle.DropDownList; opacityBox.SetBounds(200, 432, 160, 30);
            foreach (int v in OpValues) opacityBox.Items.Add(v == 100 ? "100 % (불투명)" : v + " %");
            Label oh = Hint("HUD 전체를 반투명하게. 낮을수록 투명 (편집 모드에서는 잘 보이게 100%)", 372, 437); oh.Width = 520;
            Dark(allSize); allSize.DropDownStyle = ComboBoxStyle.DropDownList; allSize.SetBounds(200, 132, 160, 30);
            Dark(textSize); textSize.DropDownStyle = ComboBoxStyle.DropDownList; textSize.SetBounds(200, 178, 160, 30);
            Dark(fontBox); fontBox.DropDownStyle = ComboBoxStyle.DropDownList; fontBox.MaxDropDownItems = 20; fontBox.SetBounds(200, 224, 360, 30);
            Dark(outline); outline.DropDownStyle = ComboBoxStyle.DropDownList; outline.SetBounds(200, 270, 160, 30);
            Dark(backdrop); backdrop.DropDownStyle = ComboBoxStyle.DropDownList; backdrop.SetBounds(200, 316, 160, 30);
            Dark(bgColor, false); bgColor.Text = "배경 색"; bgColor.TextImageRelation = TextImageRelation.ImageBeforeText; bgColor.SetBounds(372, 314, 150, 34);
            Dark(resetBtn, false); resetBtn.Text = "위치·크기 처음대로"; resetBtn.SetBounds(200, 380, 200, 36);
            Label rh = Hint("HUD 상자들의 위치와 크기를 처음 상태로 되돌립니다", 412, 386);
            p2.Controls.AddRange(new Control[] { RowLabel("HUD 색", 88), allColor, RowLabel("전체 크기", 135), allSize, RowLabel("글자 크기", 181), textSize,
                RowLabel("글꼴", 227), fontBox, RowLabel("테두리 굵기", 273), outline, RowLabel("배경", 319), backdrop, bgColor,
                RowLabel("배치", 386), resetBtn, rh, allSwatch, RowLabel("투명도", 435), opacityBox, oh });

            // 3) 적기 링·레이더
            Panel p3 = pages[2];
            p3.Controls.Add(PageTitle("적기 링·레이더", "화면 가운데 원과 그 테두리의 적기·레이더 표적 표시"));
            Dark(ringSize); ringSize.DropDownStyle = ComboBoxStyle.DropDownList; ringSize.SetBounds(200, 84, 120, 30);
            Dark(centerRing, false); centerRing.Text = "화면 가운데로 맞추기"; centerRing.SetBounds(332, 82, 200, 34);
            Label r2 = new Label(); r2.Text = "빨강 ≤"; r2.SetBounds(200, 135, 56, 28); r2.ForeColor = Color.FromArgb(255, 110, 110); r2.TextAlign = ContentAlignment.MiddleLeft;
            Dark(nearBox); nearBox.DropDownStyle = ComboBoxStyle.DropDownList; nearBox.SetBounds(258, 134, 90, 30);
            Label r3 = new Label(); r3.Text = "주황 ≤"; r3.SetBounds(366, 135, 56, 28); r3.ForeColor = Color.FromArgb(255, 170, 70); r3.TextAlign = ContentAlignment.MiddleLeft;
            Dark(farBox); farBox.DropDownStyle = ComboBoxStyle.DropDownList; farBox.SetBounds(424, 134, 90, 30);
            Label r4 = Hint("그보다 멀면 노랑", 528, 137);
            Dark(mapEn); mapEn.Text = "미니맵 적기 표시 (발견된 적 · 거리 포함)"; mapEn.SetBounds(200, 182, 500, 30);
            Dark(radTr); radTr.Text = "레이더 표적 추적 (TWS)"; radTr.SetBounds(200, 222, 230, 30);
            Label rr = Hint("레이더 화면 맨 위 거리", 440, 225); rr.Width = 150;
            Dark(radRange); radRange.DropDownStyle = ComboBoxStyle.DropDownList; radRange.SetBounds(596, 223, 110, 30);
            foreach (double v in RadarRanges) radRange.Items.Add(v + " km");
            p3.Controls.AddRange(new Control[] { RowLabel("링 지름", 87), ringSize, centerRing, RowLabel("거리 색", 137), r2, nearBox, r3, farBox, r4,
                RowLabel("적기", 185), mapEn, RowLabel("레이더", 225), radTr, rr, radRange });
            ComboBox fovBox = new ComboBox(); Dark(fovBox); fovBox.DropDownStyle = ComboBoxStyle.DropDownList; fovBox.SetBounds(296, 315, 100, 30);
            int[] fovVals = { 60, 65, 70, 75, 80, 85, 90, 95, 100, 110 };
            foreach (int v in fovVals) fovBox.Items.Add(v + " °");
            fovBox.SelectedIndex = NearestI(fovVals, (int)Math.Round(app.Cfg.CamFov));
            fovBox.SelectedIndexChanged += delegate { if (fovBox.SelectedIndex >= 0) { app.Cfg.CamFov = fovVals[fovBox.SelectedIndex]; app.Save(); } };
            Label fh = Hint("하늘 표시가 실제 비행장보다 가운데 쪽이면 값을 올리고, 바깥쪽이면 내리세요", 408, 318); fh.Width = 470;
            Label n2 = new Label(); n2.Text = "화면 시야각"; n2.ForeColor = CSub; n2.SetBounds(200, 315, 90, 28); n2.TextAlign = ContentAlignment.MiddleLeft;
            p3.Controls.AddRange(new Control[] { RowLabel("비행장", 317), n2, fovBox, fh });
            ComboBox spanBox = new ComboBox(); Dark(spanBox); spanBox.DropDownStyle = ComboBoxStyle.DropDownList; spanBox.SetBounds(296, 273, 100, 30);
            double[] spanVals = { 30, 45, 60, 70, 80, 90, 100, 120 };
            foreach (double v in spanVals) spanBox.Items.Add("± " + v + "°");
            Label sh = Hint("", 408, 276); sh.Width = 460;
            Label s1 = new Label(); s1.Text = "레이더 좌우 끝"; s1.ForeColor = CSub; s1.SetBounds(196, 273, 100, 28); s1.TextAlign = ContentAlignment.MiddleLeft;
            bool spanSync = false;
            string spanFor = null;
            EventHandler spanRefresh = delegate
            {
                string vt = app.LastVType;
                if (spanFor == vt) return;
                spanFor = vt;
                spanSync = true;
                spanBox.SelectedIndex = NearestD(spanVals, app.Cfg.SpanFor(vt));
                spanSync = false;
                sh.Text = "게임 레이더 화면 위 \"-100° 100°\" 숫자와 맞추기 · 지금 기체: " + (string.IsNullOrEmpty(vt) ? "(아직 모름)" : vt);
            };
            spanRefresh(null, EventArgs.Empty);
            spanBox.SelectedIndexChanged += delegate
            {
                if (spanSync || spanBox.SelectedIndex < 0 || string.IsNullOrEmpty(app.LastVType)) return;
                app.Cfg.RadarSpan[app.LastVType] = (float)spanVals[spanBox.SelectedIndex]; app.Save();
            };
            stTimer.Tick += spanRefresh;
            p3.Controls.AddRange(new Control[] { s1, spanBox, sh });
            CheckBox ringRad = new CheckBox(); Dark(ringRad); ringRad.Text = "링에 레이더 적 위치 (하늘색 ◆)"; ringRad.SetBounds(200, 357, 250, 30); ringRad.Checked = app.Cfg.RingRadarMarks;
            ringRad.CheckedChanged += delegate { app.Cfg.RingRadarMarks = ringRad.Checked; app.Save(); };
            p3.Controls.AddRange(new Control[] { RowLabel("링 표시", 359), ringRad });
            // 비행장 표시: 아군·적 × 링·하늘 표시 네 가지를 따로 켜고 끔
            CheckBox ringHome = new CheckBox(); Dark(ringHome); ringHome.Text = "링 아군 (파랑)"; ringHome.SetBounds(200, 397, 160, 30); ringHome.Checked = app.Cfg.RingHomes;
            ringHome.CheckedChanged += delegate { app.Cfg.RingHomes = ringHome.Checked; app.Save(); };
            CheckBox ringFoe = new CheckBox(); Dark(ringFoe); ringFoe.Text = "링 적 (보라)"; ringFoe.SetBounds(365, 397, 150, 30); ringFoe.Checked = app.Cfg.RingFoeBases;
            ringFoe.CheckedChanged += delegate { app.Cfg.RingFoeBases = ringFoe.Checked; app.Save(); };
            CheckBox arHome = new CheckBox(); Dark(arHome); arHome.Text = "하늘 아군 (파랑)"; arHome.SetBounds(520, 397, 170, 30); arHome.Checked = app.Cfg.ArHomes;
            arHome.CheckedChanged += delegate { app.Cfg.ArHomes = arHome.Checked; app.Save(); };
            CheckBox arFoe = new CheckBox(); Dark(arFoe); arFoe.Text = "하늘 적 (보라)"; arFoe.SetBounds(695, 397, 165, 30); arFoe.Checked = app.Cfg.ArFoes;
            arFoe.CheckedChanged += delegate { app.Cfg.ArFoes = arFoe.Checked; app.Save(); };
            CheckBox miniB = new CheckBox(); Dark(miniB); miniB.Text = "적 미니베이스(폭격 지점)도 표시 · 빨간 폭탄, 아군이 나보다 가까우면 검은 폭탄 + X"; miniB.SetBounds(200, 433, 640, 30); miniB.Checked = app.Cfg.MiniBases;
            miniB.CheckedChanged += delegate { app.Cfg.MiniBases = miniB.Checked; app.Save(); };
            Label bh = Hint("활주로 = 비행장, 폭탄 = 미베 (부수면 사라짐) · 하늘 표시는 표시 항목의 \"비행장 하늘 표시 (AR)\"를 켜야 보입니다", 200, 469); bh.Width = 640;
            p3.Controls.AddRange(new Control[] { RowLabel("비행장 표시", 399), ringHome, ringFoe, arHome, arFoe, RowLabel("미니베이스", 435), miniB, bh });

            // 4) 경고
            Panel p4 = pages[3];
            p4.Controls.Add(PageTitle("경고", "넘으면 빨갛게 깜박이는 값들"));
            Button vneBtn = new Button(); Dark(vneBtn, false); vneBtn.Text = "기체 파괴 속도 표…";
            vneBtn.SetBounds(200, 82, 240, 36);
            vneBtn.Click += delegate { app.ShowVneForm(); };
            Label vh = Hint("기체마다 이 속도의 94%를 넘으면 조준점 아래에 빨간 속도가 뜹니다", 200, 126); vh.Width = 640;
            Button toItems = new Button(); Dark(toItems, false); toItems.Text = "표시 항목에서 경고 고르기"; toItems.SetBounds(200, 176, 240, 36);
            toItems.Click += delegate { ShowPage(0); };
            Label ih = Hint("항목마다 경고 스위치를 켜고 조건(이상·이하)과 기준값을 넣습니다 · 예: 연료 남은시간(애프터버너) 이하 120", 200, 220); ih.Width = 660;
            p4.Controls.AddRange(new Control[] { RowLabel("과속", 88), vneBtn, vh, RowLabel("항목별 경고", 182), toItems, ih });

            // 5) 기타
            Panel p5 = pages[4];
            p5.Controls.Add(PageTitle("기타", "켜고 끄는 방식"));
            Dark(hideFg); hideFg.Text = "게임 화면이 아닐 때 HUD 숨기기"; hideFg.SetBounds(30, 84, 500, 30);
            Dark(openStart); openStart.Text = "프로그램을 켤 때 이 창 열기"; openStart.SetBounds(30, 122, 500, 30);
            p5.Controls.AddRange(new Control[] { hideFg, openStart });
            Label akl = new Label(); akl.Text = "받음각 제한"; akl.ForeColor = CSub; akl.SetBounds(30, 214, 140, 30); akl.TextAlign = ContentAlignment.MiddleLeft;
            ComboBox aks = new ComboBox(); Dark(aks); aks.DropDownStyle = ComboBoxStyle.DropDownList; aks.SetBounds(176, 214, 190, 30);
            aks.Items.Add("출격할 때 꺼짐"); aks.Items.Add("출격할 때 켜짐");
            aks.SelectedIndex = app.Cfg.AoaLimStartOn ? 1 : 0;
            aks.SelectedIndexChanged += delegate { app.Cfg.AoaLimStartOn = aks.SelectedIndex == 1; app.Save(); };
            Label akh = new Label(); akh.ForeColor = CMuted; akh.SetBounds(30, 254, 820, 44);
            akh.Text = "키는 \"표시 항목\" 표의 받음각 제한 줄, 그림 칸에서 정합니다. 게임은 이 상태를 알려 주지 않아서 키로 따라갑니다.\n출격할 때마다 이 상태로 돌아갑니다. HUD 표시가 게임과 반대면 이것을 바꿔 맞추세요.";
            p5.Controls.AddRange(new Control[] { akl, aks, akh });
            // 편집 모드 격자
            Label gl = new Label(); gl.Text = "편집 모드"; gl.ForeColor = CSub; gl.SetBounds(30, 318, 140, 30); gl.TextAlign = ContentAlignment.MiddleLeft;
            CheckBox gShow = new CheckBox(); Dark(gShow); gShow.Text = "격자 보기"; gShow.SetBounds(176, 318, 130, 30); gShow.Checked = app.Cfg.EditGrid;
            gShow.CheckedChanged += delegate { app.Cfg.EditGrid = gShow.Checked; app.Save(); app.UpdateGrid(); };
            CheckBox gSnap = new CheckBox(); Dark(gSnap); gSnap.Text = "격자에 붙이기"; gSnap.SetBounds(316, 318, 150, 30); gSnap.Checked = app.Cfg.GridSnap;
            gSnap.CheckedChanged += delegate { app.Cfg.GridSnap = gSnap.Checked; app.Save(); };
            Label gsl = new Label(); gsl.Text = "칸 크기"; gsl.ForeColor = CSub; gsl.SetBounds(480, 318, 70, 30); gsl.TextAlign = ContentAlignment.MiddleLeft;
            ComboBox gSize = new ComboBox(); Dark(gSize); gSize.DropDownStyle = ComboBoxStyle.DropDownList; gSize.SetBounds(552, 318, 110, 30);
            int[] gVals = { 10, 20, 40, 80 };
            foreach (int v in gVals) gSize.Items.Add(v + " px");
            gSize.SelectedIndex = NearestI(gVals, app.Cfg.GridPx);
            gSize.SelectedIndexChanged += delegate { if (gSize.SelectedIndex >= 0) { app.Cfg.GridPx = gVals[gSize.SelectedIndex]; app.Save(); app.UpdateGrid(); } };
            Label gh = new Label(); gh.ForeColor = CMuted; gh.SetBounds(30, 356, 820, 44);
            gh.Text = "편집 모드에서 화면에 격자를 깔고, 항목을 끌거나 늘릴 때 격자 선에 붙입니다. 노란 선 = 화면 가운데.\n끌 때 Shift 를 누르고 있으면 붙지 않고 자유롭게 움직입니다.";
            p5.Controls.AddRange(new Control[] { gl, gShow, gSnap, gsl, gSize, gh });
            // HUD 크기 맞춤 (해상도)
            Label rl = new Label(); rl.Text = "HUD 크기 맞춤"; rl.ForeColor = CSub; rl.SetBounds(30, 422, 140, 30); rl.TextAlign = ContentAlignment.MiddleLeft;
            ComboBox rMode = new ComboBox(); Dark(rMode); rMode.DropDownStyle = ComboBoxStyle.DropDownList; rMode.SetBounds(176, 422, 290, 30);
            rMode.Items.Add("자동 (화면 해상도에 맞춰 줄이고 늘림)"); rMode.Items.Add("끔 (2560x1440 기준 크기 그대로)"); rMode.Items.Add("직접 배율");
            ComboBox rScale = new ComboBox(); Dark(rScale); rScale.DropDownStyle = ComboBoxStyle.DropDownList; rScale.SetBounds(476, 422, 110, 30);
            int[] rVals = { 50, 60, 65, 70, 75, 80, 85, 90, 95, 100, 110, 125, 150 };
            foreach (int v in rVals) rScale.Items.Add(v + " %");
            rScale.SelectedIndex = NearestI(rVals, (int)Math.Round(app.Cfg.ResScale * 100));
            Label rHint = new Label(); rHint.ForeColor = CMuted; rHint.SetBounds(30, 460, 820, 66);
            Action rInfo = delegate
            {
                rScale.Enabled = app.Cfg.ResMode == 2;
                Rectangle sb = Screen.PrimaryScreen.Bounds;
                rHint.Text = "지금 화면 " + sb.Width + "x" + sb.Height + " → HUD 배율 " + (int)Math.Round(App.ResK * 100) + "%  (항목별 크기와 따로 곱해짐)\n" +
                    "자동: 1080p 면 75%, 1440p 면 100%. 글자는 2560x1440 때 크기보다 작아지지 않음.\n게임 화면 읽기(RWR·레이더·과속 글자)는 이 설정과 상관없이 실제 해상도에 맞춰 읽습니다.";
            };
            rMode.SelectedIndex = app.Cfg.ResMode;
            rInfo();
            rMode.SelectedIndexChanged += delegate { if (rMode.SelectedIndex < 0) return; app.Cfg.ResMode = rMode.SelectedIndex; app.ApplyResScale(); rInfo(); };
            rScale.SelectedIndexChanged += delegate { if (rScale.SelectedIndex < 0) return; app.Cfg.ResScale = rVals[rScale.SelectedIndex] / 100f; if (app.Cfg.ResMode == 2) app.ApplyResScale(); rInfo(); };
            p5.Controls.AddRange(new Control[] { rl, rMode, rScale, rHint });

            // ---- 맨 아래 ----
            // 플랩 단계: 지금(마지막으로) 탄 기체에 맞게 고름, 기체별로 기억
            Label fl = new Label(); fl.Text = "플랩 단계"; fl.ForeColor = CSub; fl.SetBounds(30, 540, 140, 30); fl.TextAlign = ContentAlignment.MiddleLeft;
            ComboBox fMode = new ComboBox(); Dark(fMode); fMode.DropDownStyle = ComboBoxStyle.DropDownList; fMode.SetBounds(176, 540, 290, 30);
            fMode.Items.Add("자동");   // 0 = 자동, 1~4 = App.FlapSets 0~3
            foreach (string nm in App.FlapSetNames) fMode.Items.Add(nm);
            Label fTypeL = new Label(); fTypeL.ForeColor = CMuted; fTypeL.SetBounds(476, 540, 420, 30); fTypeL.TextAlign = ContentAlignment.MiddleLeft;
            Label fh2 = new Label(); fh2.ForeColor = CMuted; fh2.SetBounds(30, 576, 820, 44); fh2.Text = "플랩 키를 누를 때 이 순서로 바뀝니다. 자동 = 기체 자료(WTRTI)에 전투 플랩이 있으면 접힘 · 전투 · 이륙, 없으면 접힘 · 이륙. 직접 고르면 그 기체만 따로 기억";
            string fType = null; bool fSync = false;
            Action fRefresh = delegate
            {
                string vt = app.LastVType;
                if (vt == fType || fMode.DroppedDown) return;
                fType = vt; fSync = true;
                fMode.Enabled = !string.IsNullOrEmpty(vt);
                int fm0;
                bool manual = !string.IsNullOrEmpty(vt) && app.Cfg.FlapModes.TryGetValue(vt, out fm0);
                fTypeL.Text = string.IsNullOrEmpty(vt) ? "아직 탄 기체 없음 (출격하면 고를 수 있음)" : "이 기체: " + vt + (manual ? "" : "  →  " + App.FlapSetNames[App.AutoFlapMode(vt)]);
                fMode.SelectedIndex = manual ? app.FlapModeOf(vt) + 1 : 0;
                fSync = false;
            };
            fMode.SelectedIndexChanged += delegate
            {
                if (fSync || fMode.SelectedIndex < 0 || string.IsNullOrEmpty(fType)) return;
                if (fMode.SelectedIndex == 0) app.Cfg.FlapModes.Remove(fType); else app.Cfg.FlapModes[fType] = fMode.SelectedIndex - 1;
                app.Save();
                fType = null;   // 옆 글자 다시 쓰기
            };
            fRefresh();
            System.Windows.Forms.Timer fTimer = new System.Windows.Forms.Timer(); fTimer.Interval = 1000; fTimer.Tick += delegate { fRefresh(); }; fTimer.Start();
            p5.Controls.AddRange(new Control[] { fl, fMode, fTypeL, fh2 });

            Panel bot = new Panel(); bot.SetBounds(0, 660, 1060, 60); bot.BackColor = CBg;
            bot.Paint += delegate (object s, PaintEventArgs e) { using (Pen p = new Pen(CLine)) e.Graphics.DrawLine(p, 0, 0, 1060, 0); };
            Dark(hideBtn, false); hideBtn.SetBounds(640, 12, 240, 36); hideBtn.Text = "창 닫기 (HUD는 계속 켜짐)";
            Dark(quitBtn, false); quitBtn.SetBounds(890, 12, 154, 36); quitBtn.Text = "HUD 끝내기";
            quitBtn.ForeColor = Color.FromArgb(255, 138, 138); quitBtn.FlatAppearance.BorderColor = Color.FromArgb(90, 42, 42);
            bot.Controls.AddRange(new Control[] { hideBtn, quitBtn });

            Controls.Add(top); Controls.Add(nav); Controls.Add(bot);
            foreach (Panel pg in pages) Controls.Add(pg);
            ShowPage(0);


            foreach (float f in Sizes) { selSize.Items.Add("크기 " + (int)Math.Round(f * 100) + "%"); allSize.Items.Add((int)Math.Round(f * 100) + " %"); }
            backdrop.Items.AddRange(BdNames);
            outline.Items.AddRange(OlNames);
            foreach (float f in TxValues) textSize.Items.Add((int)Math.Round(f * 100) + " %");
            foreach (int v in RingValues) ringSize.Items.Add(v + " px");
            foreach (double v in NearValues) nearBox.Items.Add(v + " km");
            foreach (double v in FarValues) farBox.Items.Add(v + " km");
            // 한글 글꼴(이름이 한글이거나 잘 알려진 한글 글꼴)을 위에, 나머지는 아래에
            List<string> ko = new List<string>(), other = new List<string>();
            using (System.Drawing.Text.InstalledFontCollection fc = new System.Drawing.Text.InstalledFontCollection())
                foreach (FontFamily ff in fc.Families)
                {
                    string n = ff.Name;
                    bool hangul = false;
                    foreach (char ch in n) if (ch >= 0xAC00 && ch <= 0xD7A3) { hangul = true; break; }
                    if (hangul || n.StartsWith("Malgun") || n.StartsWith("Nanum") || n.StartsWith("Noto Sans KR") || n.StartsWith("Noto Serif KR")) ko.Add(n); else other.Add(n);
                }
            ko.Sort(StringComparer.CurrentCulture); other.Sort(StringComparer.CurrentCulture);
            foreach (string n in ko) fontBox.Items.Add(n);
            fontBox.Items.Add(FontSep);
            foreach (string n in other) fontBox.Items.Add(n);

            grid.CurrentCellDirtyStateChanged += delegate
            {
                if (grid.IsCurrentCellDirty && !(grid.CurrentCell is DataGridViewTextBoxCell)) grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            grid.CellValueChanged += OnCell;
            grid.DataError += delegate (object s, DataGridViewDataErrorEventArgs e) { e.ThrowException = false; };
            grid.CurrentCellChanged += delegate
            {
                if (grid.CurrentCell == null) return;
                IndDef x = grid.Rows[grid.CurrentCell.RowIndex].Tag as IndDef;
                HudItem it = null;
                if (x != null) it = app.FindItem(x.Graphic != null ? x.Graphic : Settings.TextKey(app.Cfg.GroupOf(x.Id)));
                if (it != sel) { sel = it; RefreshSel(); }
            };

            selColor.Click += delegate
            {
                HudItem it = sel;
                if (it == null) return;
                ContextMenuStrip cm = new ContextMenuStrip();
                App.AddColorItems(cm.Items, delegate (Color c) { it.Cfg.Col = c; app.Save(); }, delegate { return app.ColorOf(it); });
                cm.Items.Add(new ToolStripMenuItem("전체 색 따르기", null, delegate { it.Cfg.Col = null; app.Save(); }));
                cm.Show(selColor, new Point(0, selColor.Height));
            };
            allColor.Click += delegate
            {
                ContextMenuStrip cm = new ContextMenuStrip();
                App.AddColorItems(cm.Items, delegate (Color c) { app.SetAllColor(c); allSwatch.BackColor = app.Cfg.Color; }, delegate { return app.Cfg.Color; });
                cm.Show(allColor, new Point(0, allColor.Height));
            };
            selSize.SelectedIndexChanged += delegate
            {
                if (syncing || sel == null || selSize.SelectedIndex < 0) return;
                sel.Cfg.Scale = Sizes[selSize.SelectedIndex];
                app.Save();
            };
            allSize.SelectedIndexChanged += delegate
            {
                if (syncing || allSize.SelectedIndex < 0) return;
                app.Cfg.Scale = Sizes[allSize.SelectedIndex];
                app.Save();
            };
            opacityBox.SelectedIndexChanged += delegate
            {
                if (syncing || opacityBox.SelectedIndex < 0) return;
                app.Cfg.Opacity = OpValues[opacityBox.SelectedIndex];
                app.Save();
            };
            backdrop.SelectedIndexChanged += delegate
            {
                if (syncing || backdrop.SelectedIndex < 0) return;
                app.Cfg.Backdrop = BdValues[backdrop.SelectedIndex];
                app.Save();
            };
            ringSize.SelectedIndexChanged += delegate
            {
                if (syncing || ringSize.SelectedIndex < 0) return;
                app.Cfg.RingDiameter = RingValues[ringSize.SelectedIndex];
                app.Save();
            };
            centerRing.Click += delegate { app.CenterRing(); };
            nearBox.SelectedIndexChanged += delegate
            {
                if (syncing || nearBox.SelectedIndex < 0) return;
                app.Cfg.NearKm = NearValues[nearBox.SelectedIndex];
                app.Save();
            };
            farBox.SelectedIndexChanged += delegate
            {
                if (syncing || farBox.SelectedIndex < 0) return;
                app.Cfg.FarKm = FarValues[farBox.SelectedIndex];
                app.Save();
            };
            textSize.SelectedIndexChanged += delegate
            {
                if (syncing || textSize.SelectedIndex < 0) return;
                app.Cfg.TextScale = TxValues[textSize.SelectedIndex];
                app.Save();
            };
            fontBox.SelectedIndexChanged += delegate
            {
                if (syncing || fontBox.SelectedIndex < 0) return;
                string n = (string)fontBox.SelectedItem;
                if (n == FontSep) { RefreshAll(); return; }
                app.Cfg.FontName = n;
                app.Save();
            };
            bgColor.Click += delegate
            {
                ContextMenuStrip cm = new ContextMenuStrip();
                Action<Color> setBg = delegate (Color c)
                {
                    app.Cfg.BackColor = c;
                    if (app.Cfg.Backdrop == 0) app.Cfg.Backdrop = 130; // 배경이 "없음"이면 보이도록 켬
                    app.Save();
                };
                cm.Items.Add(new ToolStripMenuItem("자동 (글자 색에 맞춰 검정/흰색)", null, delegate { app.Cfg.BackColor = null; app.Save(); }));
                cm.Items.Add(new ToolStripMenuItem("검정", App.Swatch(Color.Black), delegate { setBg(Color.Black); }));
                cm.Items.Add(new ToolStripMenuItem("짙은 남색", App.Swatch(Color.FromArgb(10, 20, 50)), delegate { setBg(Color.FromArgb(10, 20, 50)); }));
                cm.Items.Add(new ToolStripMenuItem("짙은 초록", App.Swatch(Color.FromArgb(10, 40, 20)), delegate { setBg(Color.FromArgb(10, 40, 20)); }));
                cm.Items.Add(new ToolStripMenuItem("회색", App.Swatch(Color.FromArgb(90, 90, 90)), delegate { setBg(Color.FromArgb(90, 90, 90)); }));
                App.AddColorItems(cm.Items, setBg, delegate { return app.Cfg.BackColor.HasValue ? app.Cfg.BackColor.Value : Color.Black; });
                cm.Show(bgColor, new Point(0, bgColor.Height));
            };
            outline.SelectedIndexChanged += delegate
            {
                if (syncing || outline.SelectedIndex < 0) return;
                app.Cfg.Outline = OlValues[outline.SelectedIndex];
                app.Save();
            };
            editBtn.CheckedChanged += delegate
            {
                if (!syncing && editBtn.Checked != app.Editing) app.ToggleEdit();
            };
            hideFg.CheckedChanged += delegate { if (!syncing) { app.Cfg.HideWhenNotFocused = hideFg.Checked; app.Save(); } };
            openStart.CheckedChanged += delegate { if (!syncing) { app.Cfg.ShowWindowOnStart = openStart.Checked; app.Save(); } };
            previewBtn.CheckedChanged += delegate { if (!syncing) { app.PreviewOn = previewBtn.Checked; RefreshAll(); } };
            radTr.CheckedChanged += delegate { if (!syncing) { app.Cfg.RadarTrack = radTr.Checked; app.Save(); } };
            radRange.SelectedIndexChanged += delegate { if (!syncing && radRange.SelectedIndex >= 0) { app.Cfg.RadarRangeKm = RadarRanges[radRange.SelectedIndex]; app.Save(); } };
            rwrPl.CheckedChanged += delegate { if (!syncing) { app.Cfg.RwrMirror = rwrPl.Checked; app.Save(); } };
            mapEn.CheckedChanged += delegate { if (!syncing) { app.Cfg.MapEnemies = mapEn.Checked; app.Save(); } };
            rwrMsl.CheckedChanged += delegate { if (!syncing) { app.Cfg.RwrMissile = rwrMsl.Checked; app.Save(); } };
            resetBtn.Click += delegate { app.ResetLayout(); };
            hideBtn.Click += delegate { Hide(); app.ControlHidden(); };
            quitBtn.Click += delegate { app.Quit(); };

            stTimer.Interval = 500;
            stTimer.Tick += delegate { UpdateStatus(); UpdateNow(); };
            stTimer.Start();
            sel = app.FindItem("alt");
        }

        // ---- 어두운 게임풍 색 ----
        static readonly Color CBg = Color.FromArgb(22, 25, 29), CPanel = Color.FromArgb(27, 32, 38), CLine = Color.FromArgb(42, 47, 54),
            CLine2 = Color.FromArgb(33, 38, 44), CFg = Color.FromArgb(223, 227, 232), CSub = Color.FromArgb(154, 163, 173),
            CMuted = Color.FromArgb(111, 120, 130), CAccent = Color.FromArgb(60, 255, 110), CAccentText = Color.FromArgb(127, 227, 154),
            CField = Color.FromArgb(30, 35, 41), CHover = Color.FromArgb(32, 38, 45), CSel = Color.FromArgb(36, 46, 60), COff = Color.FromArgb(58, 65, 74),
            CRed = Color.FromArgb(255, 107, 107);
        readonly List<Panel> pages = new List<Panel>();
        readonly List<Button> navBtns = new List<Button>();
        readonly TextBox search = new TextBox();
        string tipText;
        readonly CheckBox onlyOn = new CheckBox();

        // 항목 표 묶음: {묶음 이름, 항목 아이디...}
        static readonly string[][] Groups = {
            new string[] { "속도", "ias_kmh", "ias_mph", "ias_kt", "tas_kmh", "tas_mph", "tas_kt", "gs_kmh", "mach" },
            new string[] { "고도·방위", "alt_m", "alt_ft", "ralt_m", "hdg" },
            new string[] { "자세·기동", "fpa", "nose", "aoa", "aos", "roll", "pitch", "vy", "vy_fpm", "g", "accel", "rollrate", "turnrate", "turnrad", "energy", "sep" },
            new string[] { "연료", "fuel_kg", "fuel_pct", "fuel_time", "range", "ab_time" },
            new string[] { "엔진", "thr", "rpm", "power", "thrust", "efficiency", "prop_pitch", "manifold", "head_temp", "oil_temp", "water_temp", "mixture", "radiator" },
            new string[] { "조종면·기어", "flaps_state", "airbrake_state", "aoa_lim", "flaps", "gear", "airbrake", "aileron", "elevator", "rudder" },
            new string[] { "적기", "enemy_near", "ring" },
            new string[] { "귀환", "home_km", "ar_base" } };

        static bool InGroups(string id)
        {
            foreach (string[] g in Groups) for (int k = 1; k < g.Length; k++) if (g[k] == id) return true;
            return false;
        }

        // 키를 정하는 칸 (받음각 제한 줄의 그림 칸): 누르면 "키 누르기…", 키보드 키나 마우스 옆·가운데 버튼을 누르면 정해짐
        string keyCap;   // 지금 키를 기다리는 항목 (null = 아님)
        bool IsKeyCell(DataGridViewRow row, int col)
        {
            IndDef x = row.Tag as IndDef;
            return x != null && col == CGfx && (x.Id == "aoa_lim" || x.Id == "flaps_state" || x.Id == "airbrake_state");
        }
        Keys GetKey(string id) { return id == "flaps_state" ? app.Cfg.FlapsKey : id == "airbrake_state" ? app.Cfg.AirbrakeKey : app.Cfg.AoaLimKey; }
        void SetKey(Keys k)
        {
            if (keyCap == "flaps_state") app.Cfg.FlapsKey = k;
            else if (keyCap == "airbrake_state") app.Cfg.AirbrakeKey = k;
            else app.Cfg.AoaLimKey = k;
            keyCap = null; app.Save(); grid.Invalidate();
        }
        void CancelKey() { if (keyCap != null) { keyCap = null; grid.Invalidate(); } }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyCap != null)
            {
                Keys k = keyData & Keys.KeyCode;
                if (k == Keys.ShiftKey || k == Keys.ControlKey || k == Keys.Menu) SetKey(k == Keys.ShiftKey ? Keys.LShiftKey : k == Keys.ControlKey ? Keys.LControlKey : Keys.LMenu);
                else if (k == Keys.Escape) CancelKey();
                else if (k == Keys.Delete || k == Keys.Back) SetKey(Keys.None);
                else SetKey(k);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void AddIndRow(IndDef x)
        {
            int ri = grid.Rows.Add();
            DataGridViewRow row = grid.Rows[ri];
            row.Tag = x;
            string nm = "   " + x.Name;
            if (x.Unit.Length > 0 && x.Unit != "°" && !x.TimeFmt) nm += " (" + x.Unit + ")";
            row.Cells[CName].Value = nm;
            row.Cells[CMode].Value = "이상";
            if (x.Graphic == null) Blank(row, CGfx);
            if (!x.TextOk) { Blank(row, CText); Blank(row, CNow); Blank(row, CAlert); Blank(row, CMode); Blank(row, CLimit); }
        }

        // 체크 칸을 켜고 끄는 스위치 모양으로 그림 (경고 스위치는 켜지면 빨강)
        void PaintSwitch(object s, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            DataGridViewRow row = grid.Rows[e.RowIndex];
            if (IsKeyCell(row, e.ColumnIndex))
            {
                e.PaintBackground(e.ClipBounds, false);
                Rectangle cb = e.CellBounds, b = new Rectangle(cb.X + 6, cb.Y + 5, cb.Width - 13, cb.Height - 11);
                string kid = ((IndDef)row.Tag).Id;
                Keys kk = GetKey(kid);
                bool none = kk == Keys.None, cap = keyCap == kid;
                string kt = cap ? "키 누르기…" : none ? "키 정하기" : KeyName(kk);
                Color kc = cap ? CAccent : none ? CMuted : CAccentText;
                using (SolidBrush bb = new SolidBrush(CField)) e.Graphics.FillRectangle(bb, b);
                using (Pen kp = new Pen(cap ? CAccent : CLine2)) e.Graphics.DrawRectangle(kp, b);
                TextRenderer.DrawText(e.Graphics, kt, grid.Font, b, kc, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                e.Handled = true;
                return;
            }
            if (!(row.Tag is IndDef) || !IsCheck(row, e.ColumnIndex)) return;
            e.PaintBackground(e.ClipBounds, false);
            bool on = e.Value is bool && (bool)e.Value;
            Rectangle r = e.CellBounds;
            int w = 34, h = 18, x = r.X + (r.Width - w) / 2, y = r.Y + (r.Height - h) / 2;
            Graphics g = e.Graphics;
            SmoothingMode sm = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color tc = on ? (e.ColumnIndex == CAlert ? CRed : CAccent) : COff;
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddArc(x, y, h, h, 90, 180);
                gp.AddArc(x + w - h, y, h, h, 270, 180);
                gp.CloseFigure();
                using (SolidBrush b = new SolidBrush(tc)) g.FillPath(b, gp);
            }
            int kx = on ? x + w - h + 3 : x + 3;
            using (SolidBrush kb = new SolidBrush(on ? Color.FromArgb(18, 30, 22) : CFg)) g.FillEllipse(kb, kx, y + 3, h - 6, h - 6);
            g.SmoothingMode = sm;
            e.Handled = true;
        }

        void ShowPage(int i)
        {
            for (int k = 0; k < pages.Count; k++) pages[k].Visible = k == i;
            for (int k = 0; k < navBtns.Count; k++)
            {
                navBtns[k].BackColor = k == i ? CSel : CBg;
                navBtns[k].ForeColor = k == i ? Color.White : CSub;
            }
        }

        bool IsOn(IndDef x)
        {
            IndCfg c = app.Ind(x.Id);
            HudItem it = x.Graphic != null ? app.FindItem(x.Graphic) : null;
            return (x.TextOk && c.Text) || (it != null && it.Cfg.Visible) || (x.TextOk && c.Alert);
        }

        // 찾기 글자 · "켜진 것만 보기"에 맞춰 줄 보이기 (묶음 이름 줄은 그 아래 보이는 줄이 있을 때만)
        void ApplyFilter()
        {
            string q = search.Text.Trim();
            bool only = onlyOn.Checked;
            grid.CurrentCell = null;
            DataGridViewRow head = null; bool any = false;
            foreach (DataGridViewRow row in grid.Rows)
            {
                IndDef x = row.Tag as IndDef;
                if (x == null) { if (head != null) head.Visible = any; head = row; any = false; continue; }
                string nm = row.Cells[CName].Value as string ?? "";
                bool vis = q.Length == 0 || nm.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                if (only && !IsOn(x)) vis = false;
                row.Visible = vis;
                any |= vis;
            }
            if (head != null) head.Visible = any;
        }

        Control PageTitle(string t, string sub)
        {
            Panel p = new Panel(); p.SetBounds(20, 10, 839, 56); p.BackColor = CBg;
            Label a = new Label(); a.Text = t; a.Font = new Font("Malgun Gothic", 14f, FontStyle.Bold); a.ForeColor = Color.White; a.SetBounds(0, 2, 839, 28);
            Label b = new Label(); b.Text = sub; b.ForeColor = CMuted; b.Font = new Font("Malgun Gothic", 9f); b.SetBounds(1, 32, 839, 20);
            p.Controls.AddRange(new Control[] { a, b });
            return p;
        }

        Label RowLabel(string t, int y)
        {
            Label l = new Label(); l.Text = t; l.ForeColor = CSub; l.SetBounds(30, y, 160, 28); l.TextAlign = ContentAlignment.MiddleLeft;
            return l;
        }

        Label Hint(string t, int x, int y)
        {
            Label l = new Label(); l.Text = t; l.ForeColor = CMuted; l.Font = new Font("Malgun Gothic", 9f); l.SetBounds(x, y, 420, 24); l.TextAlign = ContentAlignment.MiddleLeft;
            return l;
        }

        // 버튼 (accent = 켜지면 초록으로 채워지는 단추형 체크)
        static void Dark(ButtonBase b, bool accent)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = CPanel; b.ForeColor = CFg;
            b.FlatAppearance.BorderColor = CLine;
            b.FlatAppearance.MouseOverBackColor = CHover;
            b.FlatAppearance.MouseDownBackColor = CSel;
            b.FlatAppearance.CheckedBackColor = accent ? CAccent : CSel;
            b.Cursor = Cursors.Hand;
            CheckBox cb = b as CheckBox;
            if (cb != null)
            {
                EventHandler upd = delegate
                {
                    cb.ForeColor = cb.Checked && accent ? Color.FromArgb(13, 42, 20) : CFg;
                    cb.FlatAppearance.BorderColor = cb.Checked ? (accent ? CAccent : CAccentText) : CLine;
                    cb.FlatAppearance.MouseOverBackColor = cb.Checked && accent ? ControlPaint.Light(CAccent, 0.35f) : CHover;
                    cb.FlatAppearance.MouseDownBackColor = cb.Checked && accent ? ControlPaint.Dark(CAccent, 0.05f) : CSel;
                };
                cb.CheckedChanged += upd;
                upd(null, EventArgs.Empty);
            }
        }

        static void Dark(CheckBox c)
        {
            c.ForeColor = CFg; c.FlatStyle = FlatStyle.Flat; c.Cursor = Cursors.Hand;
            c.FlatAppearance.BorderColor = CSub; c.FlatAppearance.CheckedBackColor = CBg;
            c.Paint += delegate (object s, PaintEventArgs e)   // 체크 상자 대신 켜고 끄는 스위치로 그림
            {
                CheckBox cb = (CheckBox)s;
                Graphics g = e.Graphics;
                using (SolidBrush bg = new SolidBrush(cb.Parent != null ? cb.Parent.BackColor : CBg)) g.FillRectangle(bg, cb.ClientRectangle);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int w = 34, h = 18, x = 0, y = (cb.Height - h) / 2;
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddArc(x, y, h, h, 90, 180); gp.AddArc(x + w - h, y, h, h, 270, 180); gp.CloseFigure();
                    using (SolidBrush b = new SolidBrush(cb.Checked ? CAccent : COff)) g.FillPath(b, gp);
                }
                using (SolidBrush kb = new SolidBrush(cb.Checked ? Color.FromArgb(18, 30, 22) : CFg))
                    g.FillEllipse(kb, cb.Checked ? x + w - h + 3 : x + 3, y + 3, h - 6, h - 6);
                TextRenderer.DrawText(g, cb.Text, cb.Font, new Rectangle(w + 12, 0, cb.Width - w - 12, cb.Height), cb.Enabled ? CFg : CMuted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
            };
            c.CheckedChanged += delegate { c.Invalidate(); };
        }

        // 글자 그룹·순서 창: 그룹을 골라 그 그룹 글자 줄의 순서를 바꾸고, 다른 그룹으로 옮기고, 한 줄 개수를 정함
        void ShowTextOrder()
        {
            Form f = new Form();
            f.Text = "글자 그룹·순서"; f.FormBorderStyle = FormBorderStyle.FixedDialog; f.MaximizeBox = false; f.MinimizeBox = false;
            f.ShowInTaskbar = false; f.StartPosition = FormStartPosition.CenterParent; f.ClientSize = new Size(580, 528);
            f.BackColor = CBg; f.ForeColor = CFg; f.Font = Font;
            Label gl = new Label(); gl.Text = "그룹"; gl.ForeColor = CSub; gl.SetBounds(16, 16, 50, 28); gl.TextAlign = ContentAlignment.MiddleLeft;
            ComboBox gBox = new ComboBox(); Dark(gBox); gBox.DropDownStyle = ComboBoxStyle.DropDownList; gBox.SetBounds(70, 16, 150, 30);
            for (int g = 1; g <= Settings.TextGroups; g++) gBox.Items.Add("그룹 " + g);
            Label gh = new Label(); gh.ForeColor = CMuted; gh.SetBounds(232, 14, 340, 36); gh.TextAlign = ContentAlignment.MiddleLeft;
            gh.Text = "그룹마다 HUD에 상자가 따로 생깁니다.\n편집 모드(F8)에서 상자를 끌어 옮기세요.";
            ListBox lb = new ListBox(); lb.SetBounds(16, 60, 350, 400); lb.BackColor = CField; lb.ForeColor = CFg; lb.BorderStyle = BorderStyle.FixedSingle;
            lb.DrawMode = DrawMode.OwnerDrawFixed; lb.ItemHeight = 30; lb.IntegralHeight = false;
            lb.DrawItem += delegate (object s, DrawItemEventArgs e)
            {
                if (e.Index < 0) return;
                bool on = (e.State & DrawItemState.Selected) != 0;
                using (SolidBrush b = new SolidBrush(on ? CSel : CField)) e.Graphics.FillRectangle(b, e.Bounds);
                IndDef x = (IndDef)lb.Items[e.Index];
                string nm = (e.Index + 1) + ".  " + x.Name + (x.Unit.Length > 0 && x.Unit != "°" && !x.TimeFmt ? " (" + x.Unit + ")" : "");
                TextRenderer.DrawText(e.Graphics, nm, lb.Font, new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height), on ? CAccentText : CFg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            };
            Label empty = new Label(); empty.Text = "이 그룹에 켜진 글자 항목이 없습니다.\n표시 항목 표에서 \"글자\"를 켜고, 아래 \"옮기기\"로 이 그룹에 넣으세요."; empty.ForeColor = CMuted;
            empty.SetBounds(28, 80, 330, 60); empty.BackColor = CField;
            Button up = new Button(), dn = new Button(), top = new Button(), bot = new Button(), mv = new Button(), close = new Button();
            Dark(up, false); up.Text = "▲ 위로"; up.SetBounds(380, 60, 184, 36);
            Dark(dn, false); dn.Text = "▼ 아래로"; dn.SetBounds(380, 102, 184, 36);
            Dark(top, false); top.Text = "맨 위로"; top.SetBounds(380, 150, 184, 34);
            Dark(bot, false); bot.Text = "맨 아래로"; bot.SetBounds(380, 190, 184, 34);
            Label ml = new Label(); ml.Text = "고른 항목을"; ml.ForeColor = CSub; ml.SetBounds(380, 246, 184, 24);
            ComboBox toBox = new ComboBox(); Dark(toBox); toBox.DropDownStyle = ComboBoxStyle.DropDownList; toBox.SetBounds(380, 272, 184, 30);
            for (int g = 1; g <= Settings.TextGroups; g++) toBox.Items.Add("그룹 " + g + "(으)로");
            Dark(mv, false); mv.Text = "옮기기"; mv.SetBounds(380, 310, 184, 34);
            Dark(close, true); close.Text = "닫기"; close.SetBounds(450, 476, 114, 36); close.Click += delegate { f.Close(); };
            Action fill = delegate
            {
                int g = gBox.SelectedIndex + 1;
                object keep = lb.SelectedItem;
                lb.Items.Clear();
                foreach (IndDef x in app.TextRows(g)) lb.Items.Add(x);
                if (keep != null && lb.Items.Contains(keep)) lb.SelectedItem = keep; else if (lb.Items.Count > 0) lb.SelectedIndex = 0;
                empty.Visible = lb.Items.Count == 0;
                toBox.SelectedIndex = g - 1;
            };
            // 이 그룹 줄 순서를 목록 순서대로 저장
            Action saveOrder = delegate
            {
                List<IndDef> all = new List<IndDef>(Inds.All);
                all.Sort(delegate (IndDef a, IndDef b) { return app.TextOrderKey(a).CompareTo(app.TextOrderKey(b)); });
                List<IndDef> inList = new List<IndDef>(); foreach (object o in lb.Items) inList.Add((IndDef)o);
                int k2 = 0;
                for (int i = 0; i < all.Count; i++) if (inList.Contains(all[i])) all[i] = inList[k2++];
                app.Cfg.TextOrder.Clear(); foreach (IndDef x in all) app.Cfg.TextOrder.Add(x.Id);
                app.Save();
                lb.Invalidate();
            };
            Action<int> moveTo = delegate (int to)
            {
                int i = lb.SelectedIndex; if (i < 0) return;
                to = Math.Max(0, Math.Min(lb.Items.Count - 1, to)); if (to == i) return;
                object o = lb.Items[i]; lb.Items.RemoveAt(i); lb.Items.Insert(to, o); lb.SelectedIndex = to;
                saveOrder();
            };
            up.Click += delegate { moveTo(lb.SelectedIndex - 1); };
            dn.Click += delegate { moveTo(lb.SelectedIndex + 1); };
            top.Click += delegate { moveTo(0); };
            bot.Click += delegate { moveTo(lb.Items.Count - 1); };
            mv.Click += delegate
            {
                IndDef x = lb.SelectedItem as IndDef; int to = toBox.SelectedIndex + 1;
                if (x == null || to < 1 || to == gBox.SelectedIndex + 1) return;
                app.Cfg.TextGroup[x.Id] = to;
                HudItem it = app.FindItem(Settings.TextKey(to)); if (it != null) it.Cfg.Visible = true;
                app.Save(); fill();
            };
            gBox.SelectedIndexChanged += delegate { fill(); };
            f.Controls.AddRange(new Control[] { gl, gBox, gh, empty, lb, up, dn, top, bot, ml, toBox, mv, close });
            empty.BringToFront();
            gBox.SelectedIndex = 0;
            f.ShowDialog(this);
        }

        static string KeyName(Keys k)
        {
            switch (k)
            {
                case Keys.XButton1: return "마우스 4";
                case Keys.XButton2: return "마우스 5";
                case Keys.MButton: return "휠 클릭";
                case Keys.LShiftKey: return "Shift";
                case Keys.LControlKey: return "Ctrl";
                case Keys.LMenu: return "Alt";
                default: return new KeysConverter().ConvertToString(k);
            }
        }

        static void Dark(ComboBox c)
        {
            c.FlatStyle = FlatStyle.Flat; c.BackColor = CField; c.ForeColor = CFg;
            c.DrawMode = DrawMode.OwnerDrawFixed; c.ItemHeight = 22;
            c.DrawItem += delegate (object s, DrawItemEventArgs e)
            {
                ComboBox cb = (ComboBox)s;
                bool hot = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
                using (SolidBrush b = new SolidBrush(hot ? CSel : CField)) e.Graphics.FillRectangle(b, e.Bounds);
                if (e.Index < 0) return;
                string t = cb.GetItemText(cb.Items[e.Index]);
                TextRenderer.DrawText(e.Graphics, t, cb.Font, new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 6, e.Bounds.Height), hot ? Color.White : CFg,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int one = 1;
            try { DwmSetWindowAttribute(Handle, 20, ref one, 4); } catch { }   // 창 제목 줄도 어둡게
            try { SendMessage(search.Handle, 0x1501, new IntPtr(1), "항목 찾기  (예: 속도, 연료)"); } catch { }
        }

        void AddCol(DataGridViewColumn c, string head, int w, bool ro)
        {
            c.HeaderText = head;
            c.Width = w;
            c.ReadOnly = ro;
            grid.Columns.Add(c);
        }

        // 해당 없는 칸은 빈 글자 칸으로 바꾸고 못 고치게
        static void Blank(DataGridViewRow row, int col)
        {
            DataGridViewTextBoxCell c = new DataGridViewTextBoxCell();
            row.Cells[col] = c;
            c.Value = "";
            c.ReadOnly = true;
            c.Style.BackColor = CPanel;
            c.Style.SelectionBackColor = CPanel;
        }

        static bool IsCheck(DataGridViewRow row, int col) { return row.Cells[col] is DataGridViewCheckBoxCell; }

        void OnCell(object s, DataGridViewCellEventArgs e)
        {
            if (syncing || e.RowIndex < 0) return;
            DataGridViewRow row = grid.Rows[e.RowIndex];
            IndDef x = row.Tag as IndDef;
            if (x == null) return;
            IndCfg c = app.Ind(x.Id);
            object v = row.Cells[e.ColumnIndex].Value;
            if (e.ColumnIndex == CText && IsCheck(row, CText))
            {
                c.Text = v is bool && (bool)v;
                if (c.Text) app.FindItem(Settings.TextKey(app.Cfg.GroupOf(x.Id))).Cfg.Visible = true; // 글자 목록이 숨겨져 있었으면 다시 보이게
            }
            else if (e.ColumnIndex == CGfx && IsCheck(row, CGfx))
            {
                HudItem it = app.FindItem(x.Graphic);
                if (it != null) it.Cfg.Visible = v is bool && (bool)v;
            }
            else if (e.ColumnIndex == CAlert && IsCheck(row, CAlert)) { c.Alert = v is bool && (bool)v; grid.InvalidateRow(e.RowIndex); }
            else if (e.ColumnIndex == CMode) c.Above = !"이하".Equals(v);
            else if (e.ColumnIndex == CLimit)
            {
                string t = v == null ? "" : v.ToString().Trim().Replace(',', '.');
                double lim;
                if (t.Length == 0) c.Limit = double.NaN;
                else if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out lim)) c.Limit = lim;
                else
                {
                    syncing = true;
                    row.Cells[CLimit].Value = double.IsNaN(c.Limit) ? "" : c.Limit.ToString("0.###", CultureInfo.InvariantCulture);
                    syncing = false;
                    MessageBox.Show("기준값은 숫자로 넣어 주세요.", "WT HUD");
                    return;
                }
            }
            else return;
            app.Save();
        }

        static int NearestI(int[] arr, int v)
        {
            int best = 0;
            for (int i = 1; i < arr.Length; i++) if (Math.Abs(arr[i] - v) < Math.Abs(arr[best] - v)) best = i;
            return best;
        }

        static int NearestD(double[] arr, double v)
        {
            int best = 0;
            for (int i = 1; i < arr.Length; i++) if (Math.Abs(arr[i] - v) < Math.Abs(arr[best] - v)) best = i;
            return best;
        }

        static int Nearest(float[] arr, float v)
        {
            int best = 0;
            for (int i = 1; i < arr.Length; i++) if (Math.Abs(arr[i] - v) < Math.Abs(arr[best] - v)) best = i;
            return best;
        }

        static void SetCell(DataGridViewCell c, object v)
        {
            if (c.IsInEditMode) return;
            if (!object.Equals(c.Value, v)) c.Value = v;
        }

        void RefreshSel()
        {
            bool old = syncing;
            syncing = true;
            try
            {
                selLabel.Text = sel == null ? "항목을 고르세요" : "선택: " + sel.Title;
                selColor.Enabled = selSize.Enabled = sel != null;
                Image oi = selColor.Image;
                selColor.Image = sel == null ? null : App.Swatch(app.ColorOf(sel));
                if (oi != null) oi.Dispose();
                if (sel != null) selSize.SelectedIndex = Nearest(Sizes, sel.Cfg.Scale);
            }
            finally { syncing = old; }
        }

        public void RefreshAll()
        {
            syncing = true;
            try
            {
                foreach (DataGridViewRow row in grid.Rows)
                {
                    IndDef x = row.Tag as IndDef;
                    if (x == null) continue;
                    IndCfg c = app.Ind(x.Id);
                    if (IsCheck(row, CText)) SetCell(row.Cells[CText], c.Text);
                    if (IsCheck(row, CGfx)) { HudItem it = app.FindItem(x.Graphic); SetCell(row.Cells[CGfx], it != null && it.Cfg.Visible); }
                    if (IsCheck(row, CAlert))
                    {
                        SetCell(row.Cells[CAlert], c.Alert);
                        SetCell(row.Cells[CMode], c.Above ? "이상" : "이하");
                        SetCell(row.Cells[CLimit], double.IsNaN(c.Limit) ? "" : c.Limit.ToString("0.###", CultureInfo.InvariantCulture));
                    }
                }
                RefreshSel();
                allSize.SelectedIndex = Nearest(Sizes, app.Cfg.Scale);
                int bi = 0;
                for (int i = 1; i < BdValues.Length; i++) if (Math.Abs(BdValues[i] - app.Cfg.Backdrop) < Math.Abs(BdValues[bi] - app.Cfg.Backdrop)) bi = i;
                backdrop.SelectedIndex = bi;
                opacityBox.SelectedIndex = NearestI(OpValues, app.Cfg.Opacity);
                allSwatch.BackColor = app.Cfg.Color;
                outline.SelectedIndex = Nearest(OlValues, app.Cfg.Outline);
                textSize.SelectedIndex = Nearest(TxValues, app.Cfg.TextScale);
                ringSize.SelectedIndex = NearestI(RingValues, app.Cfg.RingDiameter);
                nearBox.SelectedIndex = NearestD(NearValues, app.Cfg.NearKm);
                farBox.SelectedIndex = NearestD(FarValues, app.Cfg.FarKm);
                int fi = fontBox.Items.IndexOf(Painter.Fam.Name);
                if (fi < 0) fi = fontBox.Items.IndexOf(app.Cfg.FontName);
                fontBox.SelectedIndex = fi;
                Image ob = bgColor.Image;
                bgColor.Image = App.Swatch(app.Cfg.BackColor.HasValue ? app.Cfg.BackColor.Value : Painter.Halo(app.Cfg.Color, 255));
                if (ob != null) ob.Dispose();
                editBtn.Checked = app.Editing;
                editBtn.Text = app.Editing ? "편집 끝내기 (" + app.Cfg.Hotkey + ")" : "편집 모드 (" + app.Cfg.Hotkey + ")";
                hideFg.Checked = app.Cfg.HideWhenNotFocused;
                openStart.Checked = app.Cfg.ShowWindowOnStart;
                    rwrMsl.Checked = app.Cfg.RwrMissile;
                rwrPl.Checked = app.Cfg.RwrMirror;
                mapEn.Checked = app.Cfg.MapEnemies;
                radTr.Checked = app.Cfg.RadarTrack;
                radRange.SelectedIndex = NearestD(RadarRanges, app.Cfg.RadarRangeKm);
                previewBtn.Checked = app.PreviewOn;
                previewBtn.Text = app.PreviewOn ? "미리보기 끄기" : "미리보기";
                UpdateStatus();
                UpdateNow();
            }
            finally { syncing = false; }
        }

        // "지금 값" 칸: 게임에서 지금 나오는 값 (경고 중이면 빨간 글씨)
        void UpdateNow()
        {
            if (!Visible) return;
            HudData d = app.Current;
            bool old = syncing;
            syncing = true;
            try
            {
                foreach (DataGridViewRow row in grid.Rows)
                {
                    IndDef x = row.Tag as IndDef;
                    if (x == null || !x.TextOk) continue;
                    string t = d.Connected ? x.Format(d) : "";
                    SetCell(row.Cells[CNow], t);
                    row.Cells[CNow].Style.ForeColor = d.Connected && app.AlertActive(x.Id, x.Get(d)) ? CRed : CSub;
                }
            }
            finally { syncing = old; }
        }

        void UpdateStatus()
        {
            HudData d = app.Current;
            if (app.Editing) { status.Text = "●  편집 중 · HUD 상자를 끌어서 옮기세요 (오른쪽 클릭 = 색·크기)"; status.ForeColor = Color.FromArgb(255, 170, 70); }
            else if (!d.Connected) { status.Text = "●  게임 연결 안 됨"; status.ForeColor = CMuted; }
            else if (d.Valid) { status.Text = "●  비행 중 · HUD 표시 중"; status.ForeColor = CAccent; }
            else { status.Text = "●  격납고 대기 중 · 전투에 들어가면 HUD가 나옵니다"; status.ForeColor = Color.FromArgb(130, 190, 255); }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!AllowClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                app.ControlHidden();
                return;
            }
            stTimer.Stop();
            base.OnFormClosing(e);
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            // 시험: WT_HUD.exe --mirror <RWR png> <출력 png> → 링에 겹칠 그림
            if (args.Length == 3 && args[0] == "--mirror") { RwrReader.MirrorFile(args[1], args[2]); return; }
            // 시험: WT_HUD.exe --conetest <폴더> → 그림마다 읽은 나침반 시야 부채꼴 방향
            if (args.Length == 2 && args[0] == "--conetest")
            {
                StringBuilder sb = new StringBuilder();
                foreach (string fn in Directory.GetFiles(args[1]))
                {
                    if (!fn.EndsWith(".png") && !fn.EndsWith(".jpg")) continue;
                    try { sb.AppendLine(Path.GetFileName(fn) + ": " + ConeReader.TestFile(fn)); } catch (Exception ex) { sb.AppendLine(Path.GetFileName(fn) + ": " + ex.Message); }
                }
                File.WriteAllText(Path.Combine(args[1], "conetest.txt"), sb.ToString(), new UTF8Encoding(false));
                return;
            }
            // 시험: WT_HUD.exe --cursortest <폴더> → 그림마다 찾은 TWS 커서 자리
            if (args.Length == 2 && args[0] == "--cursortest")
            {
                StringBuilder sb = new StringBuilder();
                foreach (string fn in Directory.GetFiles(args[1], "*.png"))
                {
                    PointF c, o; bool ok = RadarScope.FindCursorInFile(fn, out c), ok2 = RadarScope.FindCircleInFile(fn, out o);
                    sb.AppendLine(Path.GetFileName(fn) + ": " + (ok ? c.X.ToString("0") + "," + c.Y.ToString("0") : "없음") + " O=" + (ok2 ? o.X.ToString("0") + "," + o.Y.ToString("0") : "-"));
                }
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cursortest.txt"), sb.ToString(), new UTF8Encoding(false));
                return;
            }
            // 시험: WT_HUD.exe --rwrcrop <폴더> → 저장된 RWR 조각(png)마다 찾은 MSL과 점수
            if (args.Length == 2 && args[0] == "--rwrcrop")
            {
                StringBuilder sb = new StringBuilder();
                string[] fs = Directory.GetFiles(args[1], "*.png"); Array.Sort(fs);
                foreach (string fn in fs)
                {
                    sb.Append(Path.GetFileNameWithoutExtension(fn)).Append(":");
                    foreach (double[] a in RwrReader.FindCrop(fn))
                        sb.Append(" ").Append((int)Math.Round(a[0])).Append("/").Append(a[1].ToString("0.00", CultureInfo.InvariantCulture)).Append("/sc").Append(a[2].ToString("0.000", CultureInfo.InvariantCulture)).Append("@").Append(a[3]).Append(",").Append(a[4]).Append(" mid").Append(a[5]);
                    sb.AppendLine();
                }
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "rwrcrop.txt"), sb.ToString(), new UTF8Encoding(false));
                return;
            }
            // 시험: WT_HUD.exe --rwrtest <폴더> → 저장된 화면마다 찾은 미사일 방향을 rwrtest.txt에 씀
            if (args.Length == 2 && args[0] == "--rwrtest")
            {
                Settings cs = Settings.Load();
                StringBuilder sb = new StringBuilder();
                string[] fs = Directory.GetFiles(args[1], "*.jpg"); Array.Sort(fs);
                foreach (string fn in fs)
                {
                    sb.Append(Path.GetFileNameWithoutExtension(fn)).Append(":");
                    List<double> pl;
                    foreach (double[] a in RwrReader.FindInFile(fn, cs.RwrX, cs.RwrY, cs.RwrSize, out pl)) sb.Append(" MSL").Append((int)Math.Round(a[0])).Append("/r").Append(a[1].ToString("0.00", CultureInfo.InvariantCulture));
                    foreach (double a in pl) sb.Append(" 적기").Append((int)Math.Round(a));
                    bool rok;
                    List<double[]> rt = RadarScope.FindInFile(fn, cs.RadarX, cs.RadarY, cs.RadarW, cs.RadarH, cs.RadarRangeKm, out rok);
                    sb.Append(rok ? "  레이더:" : "  레이더화면없음");
                    foreach (double[] t in rt) sb.Append(" ").Append((int)Math.Round(t[0])).Append("°/").Append(t[1].ToString("0.0", CultureInfo.InvariantCulture)).Append("km");
                    sb.AppendLine();
                }
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "rwrtest.txt"), sb.ToString(), new UTF8Encoding(false));
                return;
            }
            bool created;
            using (Mutex mx = new Mutex(true, "WT_HUD_single_instance", out created))
            {
                if (!created)
                {
                    MessageBox.Show("WT HUD가 이미 실행 중입니다.\n작업 표시줄 오른쪽 아래의 HUD 아이콘을 확인하세요.", "WT HUD");
                    return;
                }
                try { N.SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += delegate (object s, ThreadExceptionEventArgs e) { Log(e.Exception); };
                AppDomain.CurrentDomain.UnhandledException += delegate (object s, UnhandledExceptionEventArgs e) { Log(e.ExceptionObject as Exception); };
                if (Array.IndexOf(args, "--quiet") >= 0) App.Quiet = true;
                if (Array.IndexOf(args, "--edit") >= 0) App.StartEdit = true;
            Application.Run(new App());
            }
        }

        public static void Log(Exception ex)
        {
            try
            {
                File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WT_HUD.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + ex + Environment.NewLine, new UTF8Encoding(false));
            }
            catch { }
        }
    }
}
