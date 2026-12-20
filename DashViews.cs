// 척항 대시보드 보기들: 홈 · 기능 화면 · 화면 효과 · 단축키 모음 (설정은 DashSettings.cs)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace CheokCheok
{
    // 모든 보기의 바탕: 굴러가는 판 + 폭이 바뀌면 잠깐 뒤 다시 짜기(스크롤 위치는 그대로)
    internal abstract class DashPage : Panel, IDashView
    {
        protected readonly DashShell Shell;
        protected readonly ScrollBody Body = new ScrollBody();
        protected readonly Dictionary<string, List<KeyCap>> Caps = new Dictionary<string, List<KeyCap>>();
        readonly Timer settle = new Timer();
        int builtWidth = -1;
        protected MainForm Owner { get { return Shell.Owner; } }
        protected int Pad { get { return DashPal.S(28); } }

        readonly string emptyStatus;

        protected DashPage(DashShell shell, string emptyStatus = null)
        {
            Shell = shell;
            this.emptyStatus = emptyStatus;
            BackColor = DashPal.Bg;
            Body.Dock = DockStyle.Fill;
            Controls.Add(Body);
            if (emptyStatus != null) Body.Paint += PaintEmptyStatus;
            settle.Interval = 120;
            settle.Tick += delegate { settle.Stop(); if (Visible) { Rebuild(); if (NeedsBuild() && Body.ClientSize.Width >= 50) settle.Start(); } };
            Resize += delegate { if (NeedsBuild()) { settle.Stop(); settle.Start(); } };
            // 숨겨져 있다가 다시 보일 때도 비어 있으면 스스로 다시 채워요(홈이 빈 칸으로 남는 일 방지)
            VisibleChanged += delegate { if (NeedsBuild()) { settle.Stop(); settle.Start(); } };
        }

        void PaintEmptyStatus(object sender, PaintEventArgs e)
        {
            if (Body.Controls.Count != 0 || Body.ClientSize.Width < 50) return;
            var area = new Rectangle(Pad, Pad, Math.Max(0, Body.ClientSize.Width - Pad * 2), DashPal.S(32));
            TextRenderer.DrawText(e.Graphics, emptyStatus, Font, area, DashPal.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        // 보이는데 내용이 비었거나 폭이 달라졌으면 다시 짜야 해요
        internal bool NeedsBuild()
        {
            return Visible && (Body.Controls.Count == 0 || Body.ClientSize.Width != builtWidth);
        }
        protected override void Dispose(bool disposing) { if (disposing) settle.Dispose(); base.Dispose(disposing); }

        // 같은 내용이면 다시 짜지 않고 그대로 보여 줘요(null이면 늘 새로 짜요)
        protected virtual string Signature(int width) { return null; }
        string builtSig;
        internal int RebuildCount;

        public virtual void Shown()
        {
            // 시작 중 아직 창이 보이지 않으면, 표시된 뒤 기존 settle 타이머가 홈을 채워요.
            if (emptyStatus != null && !Visible && Body.Controls.Count == 0) return;
            string sig = Body.Controls.Count > 0 && builtWidth == Body.ClientSize.Width ? Signature(Body.ClientSize.Width) : null;
            if (sig != null && sig == builtSig) { RefreshSwitches(); return; }
            Rebuild();
        }

        internal void Rebuild()
        {
            if (Body.ClientSize.Width < 50) { builtWidth = -1; builtSig = null; return; }
            if (emptyStatus != null && Body.Controls.Count == 0 && Body.Visible)
            {
                Body.Invalidate();
                Body.Update();
            }
            RebuildCount++;
            Point scroll = new Point(-Body.AutoScrollPosition.X, -Body.AutoScrollPosition.Y);
            Body.SuspendLayout();
            Body.AutoScrollPosition = new Point(0, 0);
            Caps.Clear();
            foreach (Control c in Body.Controls.Cast<Control>().ToList()) { Body.Controls.Remove(c); c.Dispose(); }
            BackColor = DashPal.Bg; Body.BackColor = DashPal.Bg;
            builtWidth = Body.ClientSize.Width;
            int h = Build(builtWidth);
            Body.AutoScrollMinSize = new Size(0, h + Pad);
            Body.ResumeLayout(true);
            if (Body.VerticalScroll.Visible && Body.ClientSize.Width != builtWidth) { builtWidth = Body.ClientSize.Width; }
            Body.AutoScrollPosition = scroll;
            builtSig = Signature(builtWidth);
            Body.Invalidate(true);
        }

        // 내용을 쌓고 전체 높이를 돌려줘요
        protected abstract int Build(int width);
        internal virtual void RefreshSwitches() { }

        public void PressKey(string id)
        {
            List<KeyCap> list;
            if (Caps.TryGetValue(id, out list)) foreach (KeyCap k in list) k.PressOnce();
        }

        // ── 만들기 도우미 ──
        protected static Label Lbl(Control parent, string text, Font font, Color color, int x, int y, int w, int h)
        {
            var l = new Label { Text = text, Font = font, ForeColor = color, BackColor = Color.Transparent, UseMnemonic = false, AutoEllipsis = true, Bounds = new Rectangle(x, y, w, h) };
            parent.Controls.Add(l);
            return l;
        }
        protected static int TextH(string text, Font f, int w)
        {
            return TextRenderer.MeasureText(text ?? "", f, new Size(Math.Max(20, w), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2;
        }
        protected Label Para(Control parent, string text, Font f, Color c, int x, int y, int w)
        {
            int h = TextH(text, f, w);
            Label l = Lbl(parent, text, f, c, x, y, w, h);
            l.AutoEllipsis = false;
            return l;
        }
        protected int Heading(string title, string sub, int w)
        {
            int y = DashPal.S(24);
            Font big = Theme.Bold(18f);
            Lbl(Body, title, big, DashPal.Ink, Pad, y, w - Pad * 2, DashPal.S(34));
            y += DashPal.S(36);
            if (!string.IsNullOrEmpty(sub)) { Label l = Para(Body, sub, Theme.Font(10f), DashPal.Sub, Pad, y, w - Pad * 2); y += l.Height + DashPal.S(4); }
            return y + DashPal.S(14);
        }
        // 글자 하나 그림 타일
        protected static Control GlyphTile(Control parent, string glyph, int x, int y, int size)
        {
            var t = new GlyphTileControl { Glyph = glyph, Bounds = new Rectangle(x, y, size, size) };
            parent.Controls.Add(t);
            return t;
        }
        // 키캡 한 줄(단축키 글자를 '+'로 갈라서 한 칸씩)
        protected int AddCaps(Control parent, string keys, string id, int x, int y)
        {
            if (string.IsNullOrEmpty(keys)) return x;
            foreach (string part in keys.Split('+'))
            {
                string p = part.Trim();
                if (p.Length == 0) continue;
                var k = new KeyCap(p) { Location = new Point(x, y) };
                parent.Controls.Add(k);
                if (id != null) { List<KeyCap> list; if (!Caps.TryGetValue(id, out list)) Caps[id] = list = new List<KeyCap>(); list.Add(k); }
                x += k.Width + DashPal.S(4);
            }
            return x;
        }
        protected static string KeysOf(string id)
        {
            HotkeyDef d = Hotkeys.ById(id);
            return d == null ? "" : d.Current;
        }
        protected void Skip(Control c, Action click)
        {
            c.Cursor = Cursors.Hand;
            c.Click += delegate { click(); };
        }
        protected static void OnAll(Control c, Action click, params Type[] except)
        {
            if (!(c is DashSwitch) && !(c is DashButton) && !(c is KeyCap) && !(c is DashChip)) { c.Click += delegate { click(); }; c.Cursor = Cursors.Hand; }
            foreach (Control k in c.Controls) OnAll(k, click);
        }
        protected static string OnText(bool on) { return on ? "켜짐" : "꺼짐"; }
    }

    // 둥근 글자 그림 타일
    internal sealed class GlyphTileControl : Control
    {
        internal string Glyph;
        internal GlyphTileControl() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(PhoneUi.Look.ParentBack(this));
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            PhoneUi.Look.FillRound(e.Graphics, DashPal.AccentSoft, new RectangleF(0, 0, Width, Height), DashPal.S(10));
            DashIcons.Draw(e.Graphics, Glyph, DashPal.AccentInk, new Rectangle(0, 0, Width, Height), (int)(Width * 0.56f));
        }
    }

    // ───────────── 홈 ─────────────
    internal sealed class DashHome : DashPage
    {
        bool choosing;
        readonly List<Tuple<DashFeature, DashSwitch, Label>> switches = new List<Tuple<DashFeature, DashSwitch, Label>>();

        internal DashHome(DashShell shell) : base(shell, "홈을 불러오는 중…") { }

        // 홈 모양에 영향을 주는 값이 그대로면 다시 짜지 않아요(탭을 오갈 때 버벅임 줄이기)
        protected override string Signature(int w)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(w).Append('|').Append(Shell.Wide).Append('|').Append(choosing).Append('|').Append(Store.GetBool("대시보드.배너닫음", false));
            sb.Append('|').Append(DashPal.Bg.ToArgb()).Append('|').Append(DashPal.Accent.ToArgb()).Append('|').Append(DashPal.Card.ToArgb()).Append('|').Append(DashPal.S(100));
            sb.Append('|').Append(Owner.DashAll.Count);
            foreach (string id in CardIds())
            {
                DashFeature f = Owner.DashFeatureOf(id);
                sb.Append('|').Append(id).Append(':').Append(f.Title).Append(':').Append(f.HasSwitch).Append(':').Append(f.Run == null);
                sb.Append(':').Append(f.KeyIds.Length > 0 ? KeysOf(f.KeyIds[0]) : (f.Id == "clipboard" ? SmartClipboard.Shortcut : ""));
            }
            return sb.ToString();
        }

        internal void ReopenBanner() { SettingsDraft.Outside(delegate { Store.SetBool("대시보드.배너닫음", false); }); if (Visible) Rebuild(); }

        internal List<string> CardIds()
        {
            string saved = Store.Get("대시보드.카드", "");
            var ids = new List<string>();
            foreach (string s in saved.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                if (Owner.DashFeatureOf(s) != null && !ids.Contains(s)) ids.Add(s);
            if (ids.Count == 0) ids.AddRange(MainForm.DashDefaultCards);
            return ids.Take(6).ToList();
        }

        protected override int Build(int w)
        {
            switches.Clear();
            int pad = Pad, cw = w - pad * 2;
            int y = Heading("홈", "자주 쓰는 기능을 스위치로 켜고, 카드를 눌러 바로 써 보세요.", w);
            if (!Store.GetBool("대시보드.배너닫음", false)) y = Banner(w, y) + DashPal.S(16);
            y = FocusStrip(w, y) + DashPal.S(16);

            int cols = Shell.Wide ? 3 : (cw < DashPal.S(560) ? 1 : 2);
            int gap = DashPal.S(16), cardH = DashPal.S(162);
            int cardW = (cw - gap * (cols - 1)) / cols;
            List<string> ids = CardIds();
            for (int i = 0; i < ids.Count; i++)
            {
                DashFeature f = Owner.DashFeatureOf(ids[i]);
                int cx = pad + (i % cols) * (cardW + gap), cy = y + (i / cols) * (cardH + gap);
                FeatureCard(f, cx, cy, cardW, cardH);
            }
            y += ((ids.Count + cols - 1) / cols) * (cardH + gap) + DashPal.S(6);

            // 더 있는 기능
            Lbl(Body, "더 있는 기능", Theme.Bold(12f), DashPal.Ink, pad, y, cw, DashPal.S(26));
            y += DashPal.S(32);
            int x = pad, rowH = DashPal.S(34) + DashPal.S(10);
            Action<DashChip> place = delegate(DashChip c)
            {
                if (x + c.Width > pad + cw && x > pad) { x = pad; y += rowH; }
                c.Location = new Point(x, y); x += c.Width + DashPal.S(10);
                Body.Controls.Add(c);
            };
            foreach (DashFeature f in Owner.DashAll)
            {
                if (ids.Contains(f.Id)) continue;
                DashFeature ff = f;
                var chip = new DashChip(f.Glyph, f.Title);
                chip.Click += delegate { Shell.ShowFeature(ff); };
                place(chip);
            }
            var all = new DashChip("all", "모두 보기 (" + Owner.DashAll.Count + "개)");
            all.Click += delegate { Shell.FeaturePage.ShowAll(); };
            place(all);
            var pick = new DashChip("pick", "카드 고르기") { Checkable = true, Checked = choosing };
            pick.Click += delegate { choosing = !choosing; Rebuild(); };
            place(pick);
            y += rowH + DashPal.S(4);

            if (choosing) y = Chooser(w, y, ids) + DashPal.S(8);

            // 처음 쓰는 분을 위한 한 줄
            var tip = new DashCard { BackColor = DashPal.Card };
            tip.PlaceAt(pad, y, cw, DashPal.S(56));
            Body.Controls.Add(tip);
            Lbl(tip, "하고 싶은 일을 모르겠으면 위쪽 찾기 칸에 글자를 쳐 보세요. 초성(ㅋㅊ)도 돼요.", Theme.Font(10f), DashPal.Ink, DashPal.S(18), 0, cw - DashPal.S(200), DashPal.S(56)).TextAlign = ContentAlignment.MiddleLeft;
            AddCaps(tip, "Ctrl+K", null, cw - DashPal.S(100), DashPal.S(14));
            return y + DashPal.S(72);
        }

        int Banner(int w, int y)
        {
            int pad = Pad, cw = w - pad * 2;
            bool narrow = cw < DashPal.S(760);
            int h = narrow ? DashPal.S(176) : DashPal.S(104);
            var b = new DashCard { BackColor = DashPal.AccentSoft, Selected = true };
            b.PlaceAt(pad, y, cw, h);
            Body.Controls.Add(b);
            GlyphTile(b, "start", DashPal.S(18), DashPal.S(18), DashPal.S(44));
            int tx = DashPal.S(76), tw = cw - tx - DashPal.S(18) - (narrow ? 0 : DashPal.S(340));
            Lbl(b, "1분 시작 — 처음이면 이것부터 해 보세요", Theme.Bold(12f), DashPal.Ink, tx, DashPal.S(16), tw, DashPal.S(26));
            Para(b, "추천 기능 5개(화면 캡처 · 글자 뽑기 · 원형 퀵 휠 · 매크로 · 압정 고정)를 한 번에 켜요. 복사 기록은 개인 정보가 있을 수 있어서 따로 켜야 해요.", Theme.Font(10f), DashPal.Ink, tx, DashPal.S(44), tw);
            var go = new DashButton("추천대로 켜고 시작", true);
            var later = new DashButton("나중에", false);
            go.FitWidth(DashPal.S(150)); later.FitWidth(DashPal.S(86));
            int by = narrow ? h - DashPal.S(52) : (h - go.Height) / 2;
            int bx = narrow ? tx : cw - go.Width - later.Width - DashPal.S(30);
            go.Location = new Point(bx, by); later.Location = new Point(bx + go.Width + DashPal.S(10), by);
            go.Click += delegate
            {
                SettingsDraft.Outside(delegate { foreach (string id in new string[] { "screen", "ocr", "macro", "wheel", "pin" }) Store.SetBool("기능." + id, true); Store.SetBool("대시보드.배너닫음", true); });
                Owner.DashApplyFeatures();
                Toast.Show("추천 기능 5개를 켰어요. 카드의 단축키를 눌러 보세요.");
                Shell.RefreshAll();
                Rebuild();
            };
            later.Click += delegate { SettingsDraft.Outside(delegate { Store.SetBool("대시보드.배너닫음", true); }); Rebuild(); };
            b.Controls.Add(go); b.Controls.Add(later);
            return y + h;
        }

        int FocusStrip(int w, int y)
        {
            int pad = Pad, cw = w - pad * 2, h = DashPal.S(64);
            var card = new DashFocusCard();
            card.PlaceAt(pad, y, cw, h);
            Body.Controls.Add(card);
            return y + h;
        }

        void FeatureCard(DashFeature f, int x, int y, int w, int h)
        {
            var card = new DashCard();
            card.PlaceAt(x, y, w, h);
            Body.Controls.Add(card);
            int p = DashPal.S(16);
            GlyphTile(card, f.Glyph, p, p, DashPal.S(40));
            int swW = DashPal.S(46);
            Lbl(card, f.Title, Theme.Bold(11.5f), DashPal.Ink, p + DashPal.S(52), p, w - p * 2 - DashPal.S(52) - swW - DashPal.S(52), DashPal.S(40)).TextAlign = ContentAlignment.MiddleLeft;
            if (f.HasSwitch)
            {
                var sw = new DashSwitch { AccessibleName = f.Title + " 켜고 끄기" };
                sw.Location = new Point(w - p - sw.Width, p + DashPal.S(7));
                sw.Set(Owner.DashFeatureEffective(f));
                var st = Lbl(card, OnText(sw.Checked), Theme.Font(9f), DashPal.Sub, w - p - sw.Width - DashPal.S(46), p + DashPal.S(10), DashPal.S(40), DashPal.S(20));
                st.TextAlign = ContentAlignment.MiddleRight;
                DashFeature ff = f;
                sw.CheckedChanged += delegate { st.Text = OnText(sw.Checked); ff.SetOn(sw.Checked); };
                card.Controls.Add(sw);
                switches.Add(Tuple.Create(f, sw, st));
            }
            Lbl(card, f.When, Theme.Font(10f), DashPal.Sub, p, DashPal.S(66), w - p * 2, DashPal.S(40)).AutoEllipsis = true;
            int ky = h - DashPal.S(48);
            string keys = f.KeyIds.Length > 0 ? KeysOf(f.KeyIds[0]) : (f.Id == "clipboard" ? SmartClipboard.Shortcut : "");
            string capId = f.KeyIds.Length > 0 ? f.KeyIds[0] : null;
            if (keys.Length > 0) AddCaps(card, keys, capId, p, ky + DashPal.S(4));
            else Lbl(card, f.Id == "clipboard" ? "" : "단축키 꺼짐", Theme.Font(9.5f), DashPal.Sub, p, ky + DashPal.S(6), DashPal.S(120), DashPal.S(20));
            var run = new DashButton(f.Run == null ? "자세히" : f.RunText, false);
            run.Height = DashPal.S(32); run.Font = Theme.Bold(9.5f); run.FitWidth(DashPal.S(80));
            run.Location = new Point(w - p - run.Width, ky);
            DashFeature fr = f;
            run.Click += delegate { if (fr.Run != null && fr.On) { try { fr.Run(); } catch (Exception ex) { Store.Log("홈 카드 " + ex); } } else Shell.ShowFeature(fr); };
            card.Controls.Add(run);
            OnAll(card, delegate { Shell.ShowFeature(fr); });
            card.WatchHover();
            card.AccessibleName = f.Title + " 카드";
        }

        int Chooser(int w, int y, List<string> ids)
        {
            int pad = Pad, cw = w - pad * 2;
            var panel = new DashCard { BackColor = DashPal.Card2, Selected = false };
            int inner = DashPal.S(16);
            Control[] chips = Owner.DashAll.Select(delegate(DashFeature f)
            {
                DashFeature ff = f;
                var c = new DashChip(f.Glyph, f.Title) { Checkable = true, Checked = ids.Contains(f.Id) };
                c.Click += delegate
                {
                    var now = CardIds();
                    if (now.Contains(ff.Id)) { if (now.Count <= 1) { Toast.Show("카드는 한 개 이상 있어야 해요."); return; } now.Remove(ff.Id); }
                    else { if (now.Count >= 6) { Toast.Show("카드는 6개까지예요. 하나를 먼저 빼 주세요."); return; } now.Add(ff.Id); }
                    SettingsDraft.Outside(delegate { Store.Set("대시보드.카드", string.Join(",", now.ToArray())); });
                    Rebuild();
                };
                return (Control)c;
            }).ToArray();
            int x = inner, cy = inner + DashPal.S(52), rowH = DashPal.S(44);
            Lbl(panel, "홈에 보일 카드를 6개까지 골라요 (지금 " + ids.Count + "개)", Theme.Bold(10.5f), DashPal.Ink, inner, inner, cw - inner * 2, DashPal.S(22));
            Lbl(panel, "눌러서 넣고 빼요. 고른 순서대로 위에서부터 보여요.", Theme.Font(9.5f), DashPal.Sub, inner, inner + DashPal.S(24), cw - inner * 2, DashPal.S(20));
            foreach (Control c in chips)
            {
                if (x + c.Width > cw - inner && x > inner) { x = inner; cy += rowH; }
                c.Location = new Point(x, cy); x += c.Width + DashPal.S(10);
                panel.Controls.Add(c);
            }
            int h = cy + rowH + inner - DashPal.S(6);
            panel.PlaceAt(pad, y, cw, h);
            Body.Controls.Add(panel);
            return y + h;
        }

        internal override void RefreshSwitches()
        {
            foreach (var t in switches)
            {
                bool want = Owner.DashFeatureEffective(t.Item1);
                if (t.Item2.Checked != want) t.Item2.Set(want);
                t.Item3.Text = OnText(want);
            }
        }
    }

    // ───────────── 기능 화면(왼쪽 메뉴의 캡처·클립보드·퀵 휠·창 정리 · 홈에서 카드를 눌렀을 때 · 모두 보기) ─────────────
    internal sealed class DashFeaturePage : DashPage
    {
        string title = "", sub = "";
        List<DashFeature> list = new List<DashFeature>();
        bool compact;
        readonly List<Tuple<DashFeature, DashSwitch, Label>> switches = new List<Tuple<DashFeature, DashSwitch, Label>>();

        internal DashFeaturePage(DashShell shell) : base(shell) { }

        internal void Show(int menu, string t, string s, params string[] ids)
        {
            title = t; sub = s; compact = false;
            list = ids.Select(id => Owner.DashFeatureOf(id)).Where(f => f != null).ToList();
            Shell.ShowView(this, menu);
        }
        internal void ShowOne(DashFeature f)
        {
            title = f.Title; sub = f.When; compact = false; list = new List<DashFeature> { f };
            Shell.ShowView(this, new int[] { 1, 2, 3, 6 }.Contains(f.Page) ? f.Page : -1);
        }
        internal void ShowAll()
        {
            title = "모든 기능 (" + Owner.DashAll.Count + "개)"; sub = "스위치로 켜고 끄고, 단추로 바로 써 봐요. 설명을 보려면 기능 이름을 눌러요.";
            compact = true; list = Owner.DashAll.ToList();
            Shell.ShowView(this, -1);
        }

        protected override int Build(int w)
        {
            switches.Clear();
            int pad = Pad, cw = w - pad * 2, p = DashPal.S(18);
            int y = Heading(title, sub, w);
            foreach (DashFeature f in list)
            {
                DashFeature ff = f;
                var card = new DashCard();
                Body.Controls.Add(card);
                int innerW = cw - p * 2;
                int top = p;
                GlyphTile(card, f.Glyph, p, p, DashPal.S(44));
                int textX = p + DashPal.S(58);
                int swW = DashPal.S(46) + DashPal.S(52);
                Lbl(card, f.Title, Theme.Bold(12f), DashPal.Ink, textX, p, cw - textX - swW - p, DashPal.S(24));
                Lbl(card, f.When, Theme.Font(10f), DashPal.Sub, textX, p + DashPal.S(24), cw - textX - swW - p, DashPal.S(22));
                if (f.HasSwitch)
                {
                    var sw = new DashSwitch { AccessibleName = f.Title + " 켜고 끄기" };
                    sw.Location = new Point(cw - p - sw.Width, p + DashPal.S(8));
                    sw.Set(Owner.DashFeatureEffective(f));
                    var st = Lbl(card, OnText(sw.Checked), Theme.Font(9f), DashPal.Sub, cw - p - sw.Width - DashPal.S(46), p + DashPal.S(12), DashPal.S(40), DashPal.S(20));
                    st.TextAlign = ContentAlignment.MiddleRight;
                    sw.CheckedChanged += delegate { st.Text = OnText(sw.Checked); ff.SetOn(sw.Checked); };
                    card.Controls.Add(sw);
                    switches.Add(Tuple.Create(f, sw, st));
                }
                top = p + DashPal.S(56);
                if (!compact)
                {
                    string how = f.Steps == null ? "" : Hotkeys.Fill(f.Steps);
                    if (how.Length > 0) { Label l = Para(card, how, Theme.Font(10f), DashPal.Ink, p, top, innerW); top += l.Height + DashPal.S(8); }
                    if (f.SwitchHint != null) { Label l = Para(card, f.SwitchHint, Theme.Font(9.5f), DashPal.Sub, p, top, innerW); top += l.Height + DashPal.S(8); }
                    foreach (string id in f.KeyIds.Take(4))
                    {
                        HotkeyDef d = Hotkeys.ById(id);
                        if (d == null || d.Digits) continue;
                        string name = d.Label.Split('|')[0];
                        Lbl(card, name, Theme.Font(9.5f), DashPal.Sub, p, top + DashPal.S(3), DashPal.S(220), DashPal.S(20));
                        AddCaps(card, d.Current, id, p + DashPal.S(228), top);
                        top += DashPal.S(32);
                    }
                    if (f.Id == "clipboard") { Lbl(card, "붙여넣기 목록", Theme.Font(9.5f), DashPal.Sub, p, top + DashPal.S(3), DashPal.S(220), DashPal.S(20)); AddCaps(card, SmartClipboard.Shortcut, null, p + DashPal.S(228), top); top += DashPal.S(32); }
                }
                else { top = p + DashPal.S(52); }
                top += DashPal.S(6);
                int bx = p;
                if (f.Run != null)
                {
                    var run = new DashButton(f.RunText, true) { Glyph = null };
                    run.FitWidth(DashPal.S(120)); run.Location = new Point(bx, top);
                    run.Click += delegate { if (!ff.On) { Toast.Show("먼저 오른쪽 위 스위치를 켜 주세요."); return; } try { ff.Run(); } catch (Exception ex) { Store.Log("기능 화면 " + ex); } };
                    card.Controls.Add(run); bx += run.Width + DashPal.S(10);
                }
                if (f.Settings != null)
                {
                    var set = new DashButton("설정 열기", false);
                    set.FitWidth(DashPal.S(100)); set.Location = new Point(bx, top);
                    set.Click += delegate { ff.Settings(); };
                    card.Controls.Add(set);
                }
                if (compact)
                {
                    var more = new DashButton("설명 보기", false);
                    more.FitWidth(DashPal.S(100)); more.Location = new Point(cw - p - more.Width, top);
                    more.Click += delegate { ShowOne(ff); };
                    card.Controls.Add(more);
                }
                int h = top + DashPal.S(36) + p;
                card.PlaceAt(pad, y, cw, h);
                card.WatchHover();
                y += h + DashPal.S(14);
            }
            if (list.Count == 0) Lbl(Body, "보여 줄 기능이 없어요.", Theme.Font(10f), DashPal.Sub, pad, y, cw, DashPal.S(24));
            return y;
        }

        internal override void RefreshSwitches()
        {
            foreach (var t in switches)
            {
                bool want = Owner.DashFeatureEffective(t.Item1);
                if (t.Item2.Checked != want) t.Item2.Set(want);
                t.Item3.Text = OnText(want);
            }
        }
    }

    // ───────────── 화면 효과 ─────────────
    internal sealed class DashEffects : DashPage
    {
        internal DashEffects(DashShell shell) : base(shell) { }

        protected override int Build(int w)
        {
            int pad = Pad, cw = w - pad * 2, p = DashPal.S(18);
            int y = Heading("화면 효과", "새 화면의 움직임 4가지와 시각 연출 4종이에요. 모두 한 번 움직이고 멈춰요.", w);

            // 움직임 줄이기
            var top = new DashCard();
            Body.Controls.Add(top);
            Lbl(top, "움직임 줄이기", Theme.Bold(12f), DashPal.Ink, p, p, cw - p * 2 - DashPal.S(100), DashPal.S(24));
            Label d1 = Para(top, "켜면 아래 움직임과 시각 연출이 모두 멈추고 바로 바뀌어요. 눈이 피곤하거나 컴퓨터가 느릴 때 좋아요.", Theme.Font(10f), DashPal.Sub, p, p + DashPal.S(28), cw - p * 2 - DashPal.S(110));
            var calm = new DashSwitch { AccessibleName = "움직임 줄이기" };
            calm.Location = new Point(cw - p - calm.Width, p + DashPal.S(4));
            calm.Set(!Motion.AllOn);
            calm.CheckedChanged += delegate
            {
                SettingsDraft.Outside(delegate { Store.SetBool("움직임.전체", !calm.Checked); });
                Motion.Apply();
                Shell.RefreshAll();
            };
            top.Controls.Add(calm);
            var five = new DashSwitch { AccessibleName = "대시보드 효과 4종" };
            int h1 = p + DashPal.S(28) + d1.Height + DashPal.S(14);
            Lbl(top, "대시보드 효과 4종 쓰기", Theme.Bold(10.5f), DashPal.Ink, p, h1, cw - p * 2 - DashPal.S(100), DashPal.S(24));
            five.Location = new Point(cw - p - five.Width, h1 - DashPal.S(1));
            five.Set(Motion.EffectOn("dash"));
            five.CheckedChanged += delegate { SettingsDraft.Outside(delegate { Store.SetBool("움직임.dash", five.Checked); }); };
            top.Controls.Add(five);
            int th = h1 + DashPal.S(36) + p;
            top.PlaceAt(pad, y, cw, th);
            y += th + DashPal.S(16);

            string[][] rows =
            {
                new string[] { "스위치 탄성", "스위치를 켜고 끌 때 손잡이가 한 번 쫀득하게 튕겨요.", "sw" },
                new string[] { "카드 들림", "홈 카드에 마우스를 올리면 1~2칸 떠오르고 테두리가 에메랄드로 바뀌어요.", "card" },
                new string[] { "버튼 물결", "큰 버튼에 마우스를 올리면 닿은 곳에서 물결이 퍼지고, 누르면 한 번 통통 튀어요.", "btn" },
                new string[] { "메뉴 막대", "왼쪽 메뉴에서 고른 항목 옆 세로 막대가 미끄러져 옮겨 가요.", "menu" },
            };
            for (int i = 0; i < rows.Length; i++)
            {
                var card = new DashCard();
                Body.Controls.Add(card);
                int rh = DashPal.S(i == 3 ? 150 : 92);
                Lbl(card, (i + 1) + ". " + rows[i][0], Theme.Bold(11.5f), DashPal.Ink, p, p, cw - p * 2 - DashPal.S(240), DashPal.S(24));
                Para(card, rows[i][1], Theme.Font(10f), DashPal.Sub, p, p + DashPal.S(26), cw - p * 2 - DashPal.S(250));
                int dx = cw - p - DashPal.S(190), dy = DashPal.S(22);
                switch (rows[i][2])
                {
                    case "sw":
                        {
                            var s = new DashSwitch { AccessibleName = "연습용 스위치" };
                            s.Location = new Point(dx + (DashPal.S(190) - s.Width) / 2, dy);
                            card.Controls.Add(s);
                            Label hint = Lbl(card, "눌러 보세요", Theme.Font(9f), DashPal.Sub, dx, dy + s.Height + DashPal.S(6), DashPal.S(190), DashPal.S(18));
                            hint.TextAlign = ContentAlignment.MiddleCenter;
                            break;
                        }
                    case "card":
                        {
                            var mini = new DashCard { BackColor = DashPal.Card2 };
                            mini.PlaceAt(dx, dy, DashPal.S(190), DashPal.S(48));
                            Lbl(mini, "마우스를 올려 보세요", Theme.Font(9.5f), DashPal.Ink, DashPal.S(12), 0, DashPal.S(166), DashPal.S(48)).TextAlign = ContentAlignment.MiddleCenter;
                            card.Controls.Add(mini); mini.WatchHover(); break;
                        }
                    case "btn": { var b = new DashButton("눌러 보세요", true); b.Width = DashPal.S(190); b.Location = new Point(dx, dy + DashPal.S(6)); card.Controls.Add(b); break; }
                    case "menu":
                        {
                            var m = new DashMenu { Width = DashPal.S(190), Height = DashPal.S(128) };
                            m.Items.Add(new DashMenu.Entry { Text = "첫째", Glyph = "home" });
                            m.Items.Add(new DashMenu.Entry { Text = "둘째", Glyph = "capture" });
                            m.Items.Add(new DashMenu.Entry { Text = "셋째", Glyph = "settings" });
                            m.Selected = 0;
                            m.ItemClicked += delegate(int idx) { m.Selected = idx; };
                            m.Location = new Point(dx, DashPal.S(12));
                            card.Controls.Add(m); break;
                        }
                }
                card.PlaceAt(pad, y, cw, rh);
                card.WatchHover();
                y += rh + DashPal.S(12);
            }

            // 시각 연출 4종(VisualFx) 바로 켜고 끄기
            Lbl(Body, "시각 연출 4종", Theme.Bold(12f), DashPal.Ink, pad, y + DashPal.S(8), cw, DashPal.S(26));
            y += DashPal.S(40);
            string[][] vfx =
            {
                new string[] { "OCR 레이저 스캔 바", "글자 뽑기를 할 때 고른 곳 위로 스캔선이 훑고 지나가요. 읽는 중이라는 걸 눈으로 알 수 있어요.", VisualFx.KeyOcrLaser },
                new string[] { "다이나믹 아일랜드식 알약 알림", "화면 위쪽 가운데에 둥근 알약 모양으로 짧은 알림을 띄워요.", VisualFx.KeyIslandToast },
                new string[] { "캡처 직후 미니 썸네일 카드", "캡처한 직후 오른쪽 아래에 작은 미리보기 카드를 띄워요.", VisualFx.KeyCaptureCard },
                new string[] { "매크로 실행 중 화면 테두리 네온", "매크로가 도는 동안 화면 가장자리에 은은한 테두리와 클릭 물결을 보여요.", VisualFx.KeyMacroNeon },
            };
            var vcard = new DashCard();
            Body.Controls.Add(vcard);
            int vr = DashPal.S(54), vy = DashPal.S(10);
            for (int i = 0; i < vfx.Length; i++)
            {
                string vkey = vfx[i][2];
                int ry = vy + i * vr;
                Lbl(vcard, vfx[i][0], Theme.Bold(10.5f), DashPal.Ink, p, ry + DashPal.S(4), cw - p * 2 - DashPal.S(80), DashPal.S(22));
                Lbl(vcard, vfx[i][1], Theme.Font(9.5f), DashPal.Sub, p, ry + DashPal.S(26), cw - p * 2 - DashPal.S(80), DashPal.S(20));
                var sw = new DashSwitch { AccessibleName = vfx[i][0] };
                sw.Location = new Point(cw - p - sw.Width, ry + (vr - sw.Height) / 2);
                sw.Set(Store.GetBool(vkey, vkey == VisualFx.KeyOcrLaser));
                sw.CheckedChanged += delegate { SettingsDraft.Outside(delegate { Store.SetBool(vkey, sw.Checked); }); };
                vcard.Controls.Add(sw);
            }
            int vh = vy * 2 + vfx.Length * vr;
            vcard.PlaceAt(pad, y, cw, vh);
            y += vh + DashPal.S(14);

            var more = new DashButton("다른 움직임도 고르기 (설정)", false);
            more.FitWidth(DashPal.S(200)); more.Location = new Point(pad, y + DashPal.S(6));
            more.Click += delegate { Owner.DashOpenSettings(SettingsGroup.Look); };
            Body.Controls.Add(more);
            return y + DashPal.S(60);
        }
    }

    // ───────────── 단축키 모음 ─────────────
    internal sealed class DashShortcuts : DashPage
    {
        string focus;
        DashCard focusCard;

        internal DashShortcuts(DashShell shell) : base(shell) { }

        internal void Select(string id) { focus = id; if (Visible) { Rebuild(); } }

        protected override int Build(int w)
        {
            int pad = Pad, cw = w - pad * 2, p = DashPal.S(16);
            int y = Heading("단축키 모음", "키를 누르면 바로 쓰는 기능이에요. 키가 겹치거나 안 잡히면 빨간 점으로 알려요. 바꾸려면 [바꾸기]를 눌러요.", w);
            focusCard = null;
            int focusY = -1;
            foreach (string gname in Hotkeys.GroupNames)
            {
                var defs = Hotkeys.All.Where(d => Hotkeys.GroupOf(d.Id) == gname).ToList();
                if (defs.Count == 0) continue;
                Lbl(Body, gname, Theme.Bold(11.5f), DashPal.Ink, pad, y, cw, DashPal.S(24));
                y += DashPal.S(30);
                int rowH = DashPal.S(48);
                var card = new DashCard();
                card.PlaceAt(pad, y, cw, rowH * defs.Count + DashPal.S(8));
                Body.Controls.Add(card);
                for (int i = 0; i < defs.Count; i++)
                {
                    HotkeyDef d = defs[i];
                    int ry = DashPal.S(4) + i * rowH;
                    if (d.Id == focus) { focusY = y + ry; var hi = new DashCard { BackColor = DashPal.AccentSoft, Radius = 8 }; hi.PlaceAt(DashPal.S(6), ry + DashPal.S(2), cw - DashPal.S(12), rowH - DashPal.S(4)); card.Controls.Add(hi); }
                    bool bad = Owner.DashKeyFailed(d.Id);
                    Lbl(card, d.Label.Split('|')[0], Theme.Font(10f), DashPal.Ink, p + DashPal.S(16), ry, Math.Max(DashPal.S(120), cw - p * 2 - DashPal.S(470)), rowH);
                    ((Label)card.Controls[card.Controls.Count - 1]).TextAlign = ContentAlignment.MiddleLeft;
                    int kx = cw - p - DashPal.S(440);
                    string keys = d.Current;
                    if (d.Digits) keys = keys + (keys.Length > 0 ? "+" : "") + "1~0";
                    if (keys.Replace("+", "").Replace("1~0", "").Length == 0 && !d.Digits) Lbl(card, "꺼짐", Theme.Font(9.5f), DashPal.Sub, kx, ry, DashPal.S(120), rowH).TextAlign = ContentAlignment.MiddleLeft;
                    else AddCaps(card, keys, d.Id, kx, ry + (rowH - DashPal.S(24)) / 2 - DashPal.S(2));
                    if (bad)
                    {
                        var l = Lbl(card, "● 못 잡았어요", Theme.Bold(9.5f), Theme.Tone(Color.FromArgb(220, 38, 38)), cw - p - DashPal.S(250), ry, DashPal.S(120), rowH);
                        l.TextAlign = ContentAlignment.MiddleLeft;
                    }
                    var change = new DashButton("바꾸기", false);
                    change.Height = DashPal.S(30); change.Font = Theme.Bold(9.5f); change.FitWidth(DashPal.S(80));
                    change.Location = new Point(cw - p - change.Width, ry + (rowH - change.Height) / 2);
                    change.Click += delegate { Owner.DashOpenKeys(); };
                    card.Controls.Add(change);
                }
                y += rowH * defs.Count + DashPal.S(8) + DashPal.S(22);
            }
            if (focusY >= 0) { int fy = focusY; BeginInvoke((Action)delegate { Body.AutoScrollPosition = new Point(0, Math.Max(0, fy - DashPal.S(120))); focus = null; }); }
            return y;
        }
    }

    // ───────────── 홈 25분 집중 타이머 카드(v1.35.0 FocusTimer를 대시보드 디자인에 맞춰 통합) ─────────────
    internal sealed class DashFocusCard : DashCard
    {
        readonly Label titleLbl, timeLbl;
        readonly DashButton mainBtn, pauseBtn, resetBtn;
        readonly GlyphTileControl icon;

        internal DashFocusCard()
        {
            AccessibleName = "25분 집중 타이머";
            icon = new GlyphTileControl { Glyph = "focus" };
            titleLbl = new Label { Text = "25분 집중 타이머", Font = Theme.Bold(10.5f), ForeColor = DashPal.Ink, BackColor = Color.Transparent, AutoEllipsis = true, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft };
            timeLbl = new Label { Text = "25:00", Font = Theme.Bold(12f), ForeColor = DashPal.AccentInk, BackColor = Color.Transparent, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft };
            mainBtn = new DashButton("집중 시작", true) { Height = DashPal.S(32), Font = Theme.Bold(9.5f) };
            pauseBtn = new DashButton("잠깐 멈춤", false) { Height = DashPal.S(32), Font = Theme.Bold(9.5f) };
            resetBtn = new DashButton("처음부터", false) { Height = DashPal.S(32), Font = Theme.Bold(9.5f) };
            mainBtn.Click += delegate { if (FocusTimer.State == FocusState.Paused) FocusTimer.Resume(); else FocusTimer.Start(); };
            pauseBtn.Click += delegate { FocusTimer.Pause(); };
            resetBtn.Click += delegate { FocusTimer.Reset(); };
            Controls.Add(icon); Controls.Add(titleLbl); Controls.Add(timeLbl);
            Controls.Add(mainBtn); Controls.Add(pauseBtn); Controls.Add(resetBtn);
            Resize += delegate { Arrange(); };
            FocusTimer.Changed += OnTimerChanged;
            Disposed += delegate { FocusTimer.Changed -= OnTimerChanged; };
            Sync();
        }

        void OnTimerChanged()
        {
            if (IsDisposed) return;
            if (IsHandleCreated && InvokeRequired) { try { BeginInvoke((Action)Sync); } catch { } return; }
            Sync();
        }

        void Sync()
        {
            if (IsDisposed) return;
            FocusState s = FocusTimer.State;
            string tag = s == FocusState.Break ? "쉬는 시간  " : s == FocusState.Paused ? "잠깐 멈춤  " : "";
            timeLbl.Text = tag + FocusTimer.Format(FocusTimer.Left);
            mainBtn.Text = s == FocusState.Paused ? "이어서" : "집중 시작";
            mainBtn.Visible = s != FocusState.Running;
            pauseBtn.Visible = s == FocusState.Running;
            resetBtn.Visible = FocusTimer.Started;
            Arrange();
            Invalidate();
        }

        void Arrange()
        {
            int p = DashPal.S(14), h = Height, tile = DashPal.S(36);
            icon.SetBounds(p, (h - tile) / 2, tile, tile);
            int right = Width - p;
            int gap = DashPal.S(8);
            if (resetBtn.Visible) { resetBtn.FitWidth(DashPal.S(84)); resetBtn.Location = new Point(right - resetBtn.Width, (h - resetBtn.Height) / 2); right -= resetBtn.Width + gap; }
            if (pauseBtn.Visible) { pauseBtn.FitWidth(DashPal.S(92)); pauseBtn.Location = new Point(right - pauseBtn.Width, (h - pauseBtn.Height) / 2); right -= pauseBtn.Width + gap; }
            if (mainBtn.Visible) { mainBtn.FitWidth(DashPal.S(96)); mainBtn.Location = new Point(right - mainBtn.Width, (h - mainBtn.Height) / 2); right -= mainBtn.Width + gap; }
            int tx = p + tile + DashPal.S(12);
            int tw = TextRenderer.MeasureText(titleLbl.Text, titleLbl.Font).Width + DashPal.S(12);
            titleLbl.SetBounds(tx, 0, tw, h - DashPal.S(4));
            timeLbl.SetBounds(tx + tw + DashPal.S(4), 0, Math.Max(DashPal.S(70), right - (tx + tw + DashPal.S(10))), h - DashPal.S(4));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int m = DashPal.S(14), bw = Math.Max(0, Width - m * 2), bh = Math.Max(2, DashPal.S(3)), by = Height - bh - DashPal.S(4);
            using (SolidBrush track = new SolidBrush(DashPal.Line)) e.Graphics.FillRectangle(track, m, by, bw, bh);
            if (FocusTimer.State != FocusState.Idle)
            {
                int fill = (int)Math.Round(bw * FocusTimer.Done);
                if (fill > 0) using (SolidBrush b = new SolidBrush(DashPal.Accent)) e.Graphics.FillRectangle(b, m, by, fill, bh);
            }
        }
    }
}
