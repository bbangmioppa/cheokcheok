// 모니터 구성별 척척 창 자리 기억: 구성(화면 위치·크기 목록)마다 본 창 자리를 설정에 저장하고, 그 구성이 다시 되면 되돌려요.
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace CheokCheok
{
    public partial class MainForm
    {
        internal static string MonitorSigForTest;
        internal const string FixedWindowKey = "화면.창크기고정";
        bool restoreQueued;

        internal void ApplyFixedWindow()
        {
            bool fixedSize = Store.GetBool(FixedWindowKey, false);
            if (fixedSize && WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Normal;
            FormBorderStyle border = fixedSize ? FormBorderStyle.FixedSingle : FormBorderStyle.Sizable;
            if (FormBorderStyle != border)
            {
                Size content = ClientSize;
                FormBorderStyle = border;
                ClientSize = content;
            }
            MaximizeBox = !fixedSize;
        }

        string placedSig;   // 지금 창 자리가 어느 구성의 것인지

        static string MonitorSig()
        {
            return MonitorSigForTest ?? string.Join(";", Screen.AllScreens.Select(s => s.Bounds)
                .OrderBy(b => b.X).ThenBy(b => b.Y)
                .Select(b => b.X + "," + b.Y + "," + b.Width + "x" + b.Height).ToArray());
        }

        // 구성이 바뀌었고 기억한 자리가 있으면 옮김(없으면 그대로). 최소화·최대화 중이면 보통 크기가 될 때 다시 해요.
        internal void RestorePlace()
        {
            if (WindowState != FormWindowState.Normal) return;
            string sig = MonitorSig();
            if (sig == placedSig) return;
            placedSig = sig;
            int[] v = Store.Get("창자리." + sig, "").Split(',').Select(t => { int n; return int.TryParse(t, out n) ? n : int.MinValue; }).ToArray();
            if (v.Length != 4 || v.Contains(int.MinValue) || v[2] <= 0 || v[3] <= 0) return;
            Bounds = MultiMon.EnsureVisible(new Rectangle(v[0], v[1], v[2], v[3]), MultiMon.Current());
        }

        // 구성이 바뀌는 순간 Windows 가 밀어 놓은 자리는 저장하지 않아요(placedSig 가 다름)
        void SavePlace()
        {
            if (!Visible || WindowState != FormWindowState.Normal || MonitorSig() != placedSig) return;
            string key = "창자리." + placedSig, value = Bounds.X + "," + Bounds.Y + "," + Bounds.Width + "," + Bounds.Height;
            if (Store.Get(key, "") != value) Store.Set(key, value);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            RestorePlace();
            Resize += delegate
            {
                if (restoreQueued) return;
                restoreQueued = true;
                BeginInvoke((Action)delegate { restoreQueued = false; RestorePlace(); });
            };
        }

        protected override void OnResizeEnd(EventArgs e) { base.OnResizeEnd(e); SavePlace(); }
    }
}
