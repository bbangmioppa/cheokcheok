// 척척 설정 정리 (v1.42.9용 · 2026-12-22)
// 흩어진 설정을 새 '설정' 화면 8묶음으로 모아요. 저장되는 이름과 값은 척척 것 그대로이고, 보이는 자리만 바꿔요.
// 예전 설정 창은 같은 칸이 또 나오지 않게 새 화면으로 넘겨요(단축키 모음과 '예전 설정 창 그대로 열기'는 예전 창을 써요).
// 새 화면(대시보드)을 안 쓰면 아무것도 바꾸지 않아요.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CheokFix
{
    public static class SettingsFix
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        static Form main; static Type tView, tGroup, tItem;
        static object view, groups;                       // 지금 붙인 설정 화면과 내가 넣은 묶음
        static object lastDraft;
        static System.Windows.Forms.Timer timer;
        sealed class Live { public object Item; public Func<string> Text; }
        static readonly List<Live> live = new List<Live>();                                  // 단추에 지금 값을 보여 주는 줄
        sealed class After { public string Key, Def; public Action<string> Do; public string Applied; public Func<string> Real; }
        static readonly List<After> afters = new List<After>();                              // [저장] 뒤에 따로 적용할 것
        static bool keepOld; static object forwarding;
        const string KBoot = "설정모음.자동시작", KAwake = "설정모음.꺼짐방지", KCalm = "설정모음.움직임이전";
        internal static Func<string, string, string> TestInput; internal static Func<string, bool> TestYes; internal static bool TestMenu; internal static ContextMenuStrip LastMenu;

        public static bool Install(Assembly cc, Form form)
        {
            main = form;
            try
            {
                if (R.Get(main, "dash") == null) return false;
                tView = R.T("DashSettingsView"); tGroup = tView.GetNestedType("Group", All); tItem = tView.GetNestedType("Item", All);
                foreach (string n in new[] { "groups", "draft", "sel" }) if (tView.GetField(n, All) == null) return false;
                foreach (string n in new[] { "Label", "Help", "Key", "Def", "Illust", "Kind", "Options", "Detail", "Act", "ActText" }) if (tItem.GetField(n, All) == null) return false;
                if (!Attach()) return false;
                timer = new System.Windows.Forms.Timer { Interval = 200 }; timer.Tick += delegate { try { Tick(); } catch (Exception e) { timer.Stop(); R.Log("설정 정리 " + e); } }; timer.Start();
                hook = Hooked; hookId = SetWindowsHookEx(5, hook, IntPtr.Zero, GetCurrentThreadId());
                Application.ApplicationExit += delegate { if (hookId != IntPtr.Zero) UnhookWindowsHookEx(hookId); hookId = IntPtr.Zero; };
                return true;
            }
            catch (Exception e) { R.Log("설정 정리를 붙이지 못했어요(원래 설정을 써요) " + e); return false; }
        }

        static bool Attach()
        {
            object shell = R.Get(main, "dash"); if (shell == null) return false;
            object v = R.Get(shell, "Settings"); if (v == null) return false;
            if (v == view && R.Get(v, "groups") == groups) return true;
            live.Clear(); afters.Clear(); object made = Build();
            view = v; groups = made; R.Set(v, "groups", made); R.Set(v, "sel", 0); lastDraft = R.Get(v, "draft");
            if (((Control)v).Visible) R.Call(v, "Rebuild");
            return true;
        }

        static void Tick()
        {
            if (main.IsDisposed || !Attach()) return;
            Forward(R.Get(main, "settingsWindow") as Form);
            object d = R.Get(view, "draft");
            // 실제 상태를 보여 주는 칸(자동 켜기·꺼짐 방지)은 밖에서 바뀌면 따라가요
            foreach (After a in afters) if (a.Real != null && !Pending(d, a.Key)) { string now = a.Real(); if (d == lastDraft && now != a.Applied) { a.Applied = now; Outside(a.Key, now); if (((Control)view).Visible) R.Call(view, "Rebuild"); } }
            if (d != lastDraft)   // [저장]이나 [취소]가 끝났어요
            {
                lastDraft = d;
                foreach (After a in afters) { string v = R.Setting(a.Key, a.Def); if (v == a.Applied) continue; a.Applied = v; try { a.Do(v); } catch (Exception e) { R.Log("설정 적용 " + a.Key + " " + e.Message); } }
            }
            if (!((Control)view).Visible) return;
            MirrorIl(d);
            foreach (Live l in live)
            {
                string want = l.Text(), old = R.Str(l.Item, "ActText"); if (want == old) continue;
                R.Set(l.Item, "ActText", want); Retitle(R.Str(l.Item, "Label"), want);
            }
        }
        static bool Pending(object d, string key) { return d != null && ((IDictionary)R.Get(d, "was")).Contains(key); }
        static void Outside(string key, string v) { R.Call(R.T("SettingsDraft"), "Outside", (Action)delegate { R.Call(R.T("Store"), "Set", key, v); }); }

        // 다시 짜지 않고 그 줄 단추의 글만 바꿔요(스크롤 자리가 그대로 있게)
        static void Retitle(string label, string text)
        {
            foreach (Control row in Deep((Control)view).Where(c => c is Panel).ToArray())
            {
                if (!row.Controls.OfType<Label>().Any(x => x.Text == label)) continue;
                Control b = row.Controls.Cast<Control>().FirstOrDefault(x => x.GetType().Name == "DashButton"); if (b == null) continue;
                int right = b.Right; b.Text = text; R.Call(b, "FitWidth", S(110)); b.Left = right - b.Width; b.Top = (row.Height - b.Height) / 2; b.Invalidate(); return;
            }
        }
        static int S(int n) { MethodInfo m = R.T("DashPal").GetMethods(All).First(x => x.Name == "S" && x.GetParameters().Length == 1); return Convert.ToInt32(m.Invoke(null, new[] { Convert.ChangeType(n, m.GetParameters()[0].ParameterType) })); }
        static IEnumerable<Control> Deep(Control c) { foreach (Control x in c.Controls) { yield return x; foreach (Control y in Deep(x)) yield return y; } }

        // ───── 값 바꾸기 ─────
        static void Put(string key, string def, string v)
        {
            object d = R.Get(view, "draft"); R.Call(d, "Default", key, def);
            R.Call(d, "Edit", (Action)delegate { R.Call(R.T("Store"), "Set", key, v); });
            R.Call(view, "ApplyLive", key); R.Call(view, "UpdateButtons");
        }
        static void Later(string id, Action a) { R.Call(R.Get(view, "draft"), "Later", id, a); R.Call(view, "UpdateButtons"); }
        static bool Yes(string text, string title) { return TestYes != null ? TestYes(text) : MessageBox.Show(main, text, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes; }

        sealed class Choice { public string Text; public bool On; public Action Do; }
        static void Menu(IEnumerable<Choice> list)
        {
            var renderer = (ToolStripRenderer)new ToolStripProfessionalRenderer((ProfessionalColorTable)Activator.CreateInstance(R.T("DashMenuColors"), true)) { RoundedEdges = false };
            Color back = (Color)R.Get(R.T("DashPal"), "Card2"), ink = (Color)R.Get(R.T("DashPal"), "Ink");
            var m = new ContextMenuStrip { ShowImageMargin = false, Font = (Font)R.Call(R.T("Theme"), "Font", 10f), BackColor = back, ForeColor = ink, Renderer = renderer };
            foreach (Choice c in list) { Choice one = c; var i = new ToolStripMenuItem((c.On ? "✓ " : "    ") + c.Text.Replace("&", "&&")) { BackColor = back, ForeColor = ink }; i.Click += delegate { one.Do(); }; m.Items.Add(i); }
            LastMenu = m; if (TestMenu) return;
            m.Closed += delegate { m.BeginInvoke((Action)delegate { m.Dispose(); }); };
            Control at = Control.FromHandle(GetFocus());
            if (at != null && at.GetType().Name == "DashButton") m.Show(at, new Point(0, at.Height)); else m.Show(Cursor.Position);
        }
        static string Input(string title, string guide, string start, Func<string, string> sample)
        {
            if (TestInput != null) return TestInput(title, start);
            Func<string, Color> pal = n => (Color)R.Get(R.T("DashPal"), n); 
            using (var f = new Form { Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent, AutoScaleMode = AutoScaleMode.None, Font = (Font)R.Call(R.T("Theme"), "Font", 10f), BackColor = pal("Card"), ForeColor = pal("Ink"), ClientSize = new Size(S(420), S(186)) })
            {
                var g = new Label { Text = guide, UseMnemonic = false, ForeColor = pal("Sub"), Bounds = new Rectangle(S(16), S(12), S(388), S(46)) };
                var t = new TextBox { Text = start, BorderStyle = BorderStyle.FixedSingle, BackColor = pal("Card2"), ForeColor = pal("Ink"), Bounds = new Rectangle(S(16), S(62), S(388), S(28)), AccessibleName = title };
                var e = new Label { UseMnemonic = false, ForeColor = pal("Sub"), Bounds = new Rectangle(S(16), S(96), S(388), S(24)) };
                Action show = delegate { try { e.Text = sample == null ? "" : sample(t.Text); } catch { e.Text = "모양을 다시 확인해 주세요."; } }; t.TextChanged += delegate { show(); }; show();
                var ok = (Button)R.Call(R.T("Ui"), "MainButton", "정하기", new Rectangle(S(304), S(134), S(100), S(36))); var no = (Button)R.Call(R.T("Ui"), "SubButton", "취소", new Rectangle(S(204), S(134), S(90), S(36)));
                ok.DialogResult = DialogResult.OK; no.DialogResult = DialogResult.Cancel; f.Controls.AddRange(new Control[] { g, t, e, no, ok }); f.AcceptButton = ok; f.CancelButton = no; R.Call(R.T("Soft"), "Skin", f);
                f.Shown += delegate { t.Focus(); t.SelectAll(); };
                return f.ShowDialog(main) == DialogResult.OK ? t.Text : null;
            }
        }

        // ───── 줄 만들기 ─────
        static object cur; static bool more;
        static object Raw(string label, string kind, string help)
        {
            object it = Activator.CreateInstance(tItem, true); FieldInfo k = tItem.GetField("Kind", All);
            R.Set(it, "Label", label); R.Set(it, "Help", help); k.SetValue(it, Enum.Parse(k.FieldType, kind)); R.Set(it, "Detail", more);
            ((IList)R.Get(cur, "Items")).Add(it); return it;
        }
        static void Page(IList list, string name, string glyph, string blurb, string illust)
        {
            cur = Activator.CreateInstance(tGroup, true); R.Set(cur, "Name", name); R.Set(cur, "Glyph", glyph); R.Set(cur, "Blurb", blurb); R.Set(cur, "Illust", illust); list.Add(cur); more = false;
        }
        static void On(string label, string key, bool def, string help) { object i = Raw(label, "Check", help); R.Set(i, "Key", key); R.Set(i, "Def", def ? "1" : "0"); }
        static void One(string label, string key, string def, string[] options, string help) { object i = Raw(label, "Choice", help); R.Set(i, "Key", key); R.Set(i, "Def", def); R.Set(i, "Options", options); }
        static void Do(string label, string text, Action act, string help) { object i = Raw(label, "Action", help); R.Set(i, "ActText", text); R.Set(i, "Act", Safe(act)); }
        static void Show(string label, Func<string> text, Action act, string help) { Func<string> t = delegate { try { return text(); } catch { return "바꾸기"; } }; Do(label, t(), act, help); IList l = (IList)R.Get(cur, "Items"); live.Add(new Live { Item = l[l.Count - 1], Text = t }); }
        static Action Safe(Action a) { return delegate { try { a(); } catch (Exception e) { R.Log("설정 줄 " + e); R.Say("열지 못했어요. 다시 해 주세요."); } }; }
        static void Then(string key, string def, Action<string> run, Func<string> real = null)
        {
            var a = new After { Key = key, Def = def, Do = run, Real = real, Applied = real != null ? real() : R.Setting(key, def) };
            if (real != null) Outside(key, a.Applied); afters.Add(a);
        }
        // 저장된 값과 보이는 이름이 다른 것
        static void Named(string label, string key, string def, string[] values, string[] names, string help)
        {
            Func<int> at = delegate { int i = Array.IndexOf(values, R.Setting(key, def)); return i < 0 ? Array.IndexOf(values, def) : i; };
            Show(label, () => names[at()] + "  ▾", delegate { int now = at(); Menu(names.Select((n, i) => new Choice { Text = n, On = i == now, Do = delegate { Put(key, def, values[i]); } })); }, help);
        }
        static void Number(string label, string key, int def, int min, int max, string unit, int[] quick, string help)
        {
            Func<int> now = delegate { int v; return int.TryParse(R.Setting(key, def.ToString()), out v) ? Math.Max(min, Math.Min(max, v)) : def; };
            Show(label, () => now() + unit + "  ▾", delegate
            {
                int n = now(); var l = quick.Select(q => new Choice { Text = q + unit + (q == def ? " (처음 값)" : ""), On = q == n, Do = delegate { Put(key, def.ToString(), q.ToString()); } }).ToList();
                l.Add(new Choice { Text = "직접 쓰기…", On = !quick.Contains(n), Do = delegate
                {
                    string s = Input(label, min + "부터 " + max + "까지 숫자로 적어 주세요.", n.ToString(), null); int v; if (s == null) return;
                    if (!int.TryParse(s.Trim(), out v) || v < min || v > max) { R.Say(min + "부터 " + max + "까지 적을 수 있어요."); return; }
                    Put(key, def.ToString(), v.ToString());
                } });
                Menu(l);
            }, help);
        }
        static void Words(string label, string key, string def, string[] quick, Func<string, string> sample, string guide, string help)
        {
            Func<string, string> s = delegate(string v) { try { return sample(v); } catch { return v; } };
            Show(label, () => s(R.Setting(key, def)) + "  ▾", delegate
            {
                string n = R.Setting(key, def); var l = quick.Select(q => new Choice { Text = s(q), On = q == n, Do = delegate { Put(key, def, q); } }).ToList();
                l.Add(new Choice { Text = "직접 쓰기…", On = !quick.Contains(n), Do = delegate { string v = Input(label, guide, n, x => "예: " + sample(x)); if (!string.IsNullOrWhiteSpace(v)) Put(key, def, v); } }); Menu(l);
            }, help);
        }
        static void Folder(string label, string key, Func<string> path, string help)
        {
            Show(label, () => R.Setting(key, "").Length == 0 ? "기본 폴더  ▾" : Short(path()) + "  ▾", delegate
            {
                Menu(new[] {
                    new Choice { Text = "폴더 고르기…", Do = delegate { using (var d = new FolderBrowserDialog { SelectedPath = path(), Description = label }) if (d.ShowDialog(main) == DialogResult.OK) Put(key, "", d.SelectedPath); } },
                    new Choice { Text = "지금 폴더 열기", Do = delegate { Directory.CreateDirectory(path()); Open(path()); } },
                    new Choice { Text = "기본 폴더로", On = R.Setting(key, "").Length == 0, Do = delegate { Put(key, "", ""); } } });
            }, help);
        }
        static string Short(string p) { string n = Path.GetFileName(p.TrimEnd('\\')); n = n.Length == 0 ? p : n; return n.Length > 14 ? n.Substring(0, 13) + "…" : n; }
        static void Open(string dir) { Process.Start("explorer.exe", "\"" + dir + "\""); }
        static void Dialog(Func<object> make) { using (var f = (Form)make()) { R.Call(R.T("Soft"), "Skin", f); f.ShowDialog(main); } }
        static object New(string type) { return Activator.CreateInstance(R.T(type), true); }
        static Action Static(string type, string name) { return delegate { R.Call(R.T(type), name); }; }
        static Action Run(string name, params object[] a) { return delegate { R.Call(main, name, a); }; }
        // 예전 설정 창을 주인으로 받는 함수(옮기기·가져오기)는 보이지 않는 빈 설정 창을 건네요
        static void WithOwner(string name, params object[] rest)
        {
            Type tf = R.T("SettingsForm"), tg = R.T("SettingsGroup"); ConstructorInfo c = tf.GetConstructors(All).First(x => !x.IsStatic && x.GetParameters().Length == 3);
            Delegate none = Wrap(c.GetParameters()[1].ParameterType, typeof(SettingsFix).GetMethod("Nothing", All));
            using (var f = (Form)c.Invoke(new object[] { Enum.Parse(tg, "General"), none, Screen.FromControl(main).WorkingArea.Size }))
            {
                f.Text = "척척 도우미"; f.StartPosition = FormStartPosition.Manual; f.Bounds = main.Bounds; IntPtr h = f.Handle;
                try { R.Call(main, name, new object[] { f }.Concat(rest).ToArray()); } finally { R.Call(R.Get(f, "Draft"), "Close"); }
            }
            object v = R.Get(main, "dash"); if (v != null && !main.IsDisposed) { R.Call(v, "RefreshAll"); if (((Control)view).Visible) R.Call(view, "Rebuild"); }
        }
        static void Nothing(object window, object group) { }
        internal static Delegate Wrap(Type type, MethodInfo to)   // 척척 안쪽 형식을 받는 함수를 object 로 받아요
        {
            var p = type.GetMethod("Invoke").GetParameters().Select(x => System.Linq.Expressions.Expression.Parameter(x.ParameterType)).ToArray();
            return System.Linq.Expressions.Expression.Lambda(type, System.Linq.Expressions.Expression.Call(to, p.Select(x => (System.Linq.Expressions.Expression)System.Linq.Expressions.Expression.Convert(x, typeof(object))).ToArray()), p).Compile();
        }
        static string KeyText(string id) { string s = (string)R.Call(R.T("Hotkeys"), "Show", R.Call(R.T("Hotkeys"), "ById", id)); return string.IsNullOrEmpty(s) ? "정하기" : s; }
        static string Work(string id) { return (string)R.Get(R.Call(R.T("Hotkeys"), "ById", id), "WorkToolSetting"); }
        static string Const(string type, string name) { return (string)R.Get(R.T(type), name); }
        static string[] Names(string type, string name) { return ((IEnumerable)R.Get(R.T(type) ?? R.Cc.GetType(type), name)).Cast<string>().ToArray(); }

        // ───── 8묶음 ─────
        static object Build()
        {
            var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(tGroup)); string[] sounds = Names("Sounds", "Names");

            Page(list, "퀵휠", "wheel", "마우스 둘레에 뜨는 휠을 켜고 꾸며요", "wheel");
            On("퀵휠 쓰기", "기능.wheel", true, "단축키를 누르면 마우스 둘레에 자주 쓰는 기능이 동그랗게 떠요.");
            Show("여는 단축키", () => KeyText("quick_wheel"), delegate { R.Call(main, "ChangeKey", R.Call(R.T("Hotkeys"), "ById", "quick_wheel")); }, "퀵휠을 여는 키예요. 새 키를 눌러 바꾸고, 다른 기능과 겹치면 알려 줘요.");
            Show("가운데 단추", () => (R.Flag(WheelWindow.KeyFind, true) ? "무엇이든 찾기" : Center(CenterId())) + "  ▾", delegate
            {
                bool find = R.Flag(WheelWindow.KeyFind, true); string now = CenterId(); string[] ids = { "smart_clip", "phrase_pick", "capture", "capture_ocr", "macro_pick", "macro_again", "money", "date", "quick_memo", "run_pick", "highlight" };
                Menu(new[] { new Choice { Text = "무엇이든 찾기", On = find, Do = delegate { Put(WheelWindow.KeyFind, "1", "1"); } } }.Concat(ids.Select(x => "key:" + x).Concat(new[] { now }).Distinct().Where(x => Center(x) != null).Select(x => new Choice { Text = Center(x), On = !find && x == now, Do = delegate { Put(Const("QuickWheel", "KeyCenter"), Const("QuickWheel", "DefaultCenter"), x); Put(WheelWindow.KeyFind, "1", "0"); } })));
            }, "휠 한가운데를 눌렀을 때 할 일이에요. '무엇이든 찾기'는 몇 글자로 기능·문구·매크로를 한꺼번에 찾아요. 매크로가 도는 동안에는 [멈추기]로 바뀌어요.");
            Do("퀵휠 열어서 고치기", "열기", delegate { if (WheelHost.Window == null) R.Call(main, "ToggleQuickWheel"); if (WheelHost.Window != null) WheelHost.Window.EnterEdit(); }, "휠을 띄우고 바로 편집을 켜요. 조각을 끌어서 자리를 바꾸고, 조각을 눌러 다른 기능으로 바꿔요. 휠에서 조각을 꾹 눌러도 편집이 켜져요.");
            more = true;
            Do("기본 배치로 되돌리기", "되돌리기", delegate
            {
                if (!Yes("퀵휠의 조각 자리, 쪽 이름, 목록에서 숨긴 것을 처음 상태로 돌릴까요?\n저장한 문구와 매크로는 그대로예요.", "퀵휠")) return;
                Draft d = Draft.Load(), from = d.Copy(); d.Defaults(); d.Save(from); R.Say("퀵휠을 기본 배치로 돌렸어요.");
            }, "조각 자리와 쪽 이름을 처음 상태로 돌려요. 저장한 문구와 매크로는 그대로예요.");

            Page(list, "캡처", "capture", "화면을 찍을 때의 모양과 저장할 곳을 정해요", "screen");
            On("찍은 뒤 작은 미리보기", "캡처미리보기", true, "찍자마자 화면에 작은 그림이 떠요.");
            On("파일로도 저장하기", "캡처파일저장", true, "'저장 + 복사'로 찍을 때 파일도 남겨요. 끄면 복사만 해요.");
            Folder("저장할 폴더", "캡처폴더", () => (string)R.Call(R.T("CaptureForm"), "CaptureDir"), "찍은 그림을 저장할 폴더예요.");
            On("파일 이름에 창 이름 붙이기", WorkFix.TitleKey, true, "캡처_날짜_시각 뒤에 찍은 창 이름을 붙여요. 예: 캡처_20261222_154000_견적서.png");
            One("파일 형식", "캡처파일형식", "PNG", new[] { "PNG", "JPG" }, "PNG는 글자가 선명하고, JPG는 파일이 작아요.");
            On("찍은 뒤 편집 창 열기", "캡처뒤편집", false, "빨간 네모·화살표·번호를 늘 그려 넣을 때 켜요. 가끔이면 찍는 화면에서 7번을 누르세요.");
            On("Win+Shift+S를 척척 캡처로", Const("SnipKeyUi", "Key"), true, "손에 익은 Win+Shift+S로 척척 캡처를 써요. 척척이 켜져 있을 때만 바뀌어요."); Then(Const("SnipKeyUi", "Key"), "1", delegate { R.Call(main, "SyncSnipKey"); });
            On("캡처를 클립보드 기록에도 넣기", "클립보드.캡처자동등록", true, "Win+Shift+S로 찍은 그림을 스마트 클립보드에도 모아요.");
            more = true;
            On("글자 뽑기 다듬기", ReadFix.Key, true, "읽은 글을 화면 글꼴로 다시 그려 견줘서, 작은 글씨의 틀린 글자를 고쳐요.");
            Show("캡처 보관 기간", () => R.Setting("캡처보관", "계속") + "  ▾", Keep, "'계속'은 그대로 두고, 30일·90일은 그보다 오래된 척척 캡처를 휴지통으로 보내요.");
            One("캡처 소리", "소리.캡처", "끄기", sounds, "찍을 때 나는 소리예요.");
            On("십자선 보이기", "캡처십자선", true, "찍을 곳을 맞추기 쉽게 마우스에 가로·세로 선을 보여요.");
            On("모자이크 단추", "캡처.모자이크단추", true, "찍는 화면에 이름·번호를 가리는 단추를 보여요(M 키).");
            On("3초 뒤 찍기 단추", "캡처.지연단추", true, "펼친 메뉴처럼 손을 떼면 사라지는 화면을 찍을 때 써요(T 키).");
            One("긴 화면 내리는 방식", "캡처.긴화면방식", "직접", new[] { "직접", "자동" }, "직접은 내려가는 것을 보며 [끝내기]나 Enter로 마쳐요. 자동은 끝까지 알아서 내리고 혼자 끝나요.");
            On("긴 화면 바로 내리기", "캡처.긴화면자동내리기", true, "'직접'일 때 고르자마자 내려가기 시작해요. 끄면 휠이나 Space로 시작해요.");
            One("긴 화면 빠르기", "캡처.긴화면속도", "보통", new[] { "보통", "빠름", "아주 빠름" }, "빠를수록 금방 끝나지만 비슷한 줄이 많은 표는 어긋날 수 있어요.");
            Named("긴 화면 기다리는 시간", "캡처.스크롤간격", "450", new[] { "300", "450", "700", "1000" }, new[] { "0.3초", "0.45초", "0.7초", "1초" }, "'자동'일 때 한 번 내리고 기다리는 시간이에요. 화면이 느리게 그려지면 늘려 주세요.");
            Named("움직임 녹화 길이", "캡처.녹화초", "10", Enumerable.Range(1, 10).Select(i => i.ToString()).ToArray(), Enumerable.Range(1, 10).Select(i => i + "초").ToArray(), "움직이는 그림을 최대 몇 초까지 찍을지 정해요. 중간에 Esc로 끝낼 수 있어요.");
            One("움직임 녹화 형식", "캡처.녹화형식", "GIF", new[] { "GIF", "MP4", "AVI" }, "GIF는 메신저에서 바로 움직이고, MP4는 작고 선명하고, AVI는 어느 PC에서나 열려요.");
            On("녹화 뒤 자르기 창", "캡처.녹화편집", true, "어디부터 어디까지 넣을지 고른 뒤 저장해요. 끄면 찍은 그대로 저장해요.");
            On("글자 뽑기 방식 알려 주기", "글씨뽑기방식안내", true, "글자를 뽑는 동안 방식과 영역을, 끝나면 뽑은 방식을 한 줄로 알려 줘요.");
            On("글자 뽑기 창 알아서 고르기", "글씨뽑기자동범위", false, "글자 뽑기 화면에서 끌지 않고 한 번 클릭하면 마우스 아래 창이 골라져요.");
            Named("형광펜 색", "형광펜색", "0", new[] { "0", "1", "2", "3", "4" }, new[] { "노랑", "연두", "분홍", "하늘", "빨강" }, "형광펜을 켰을 때 처음 색이에요.");
            Number("형광펜 굵기", "형광펜굵기", 18, 4, 60, "", new[] { 8, 12, 18, 28, 40 }, "긋는 동안 마우스 휠로도 바꿀 수 있어요.");
            Number("형광펜 진하기", "형광펜진하기", 41, 15, 90, "%", new[] { 25, 41, 60, 80 }, "클수록 진해요.");
            Number("반투명 정도", "창불투명도", 75, 35, 95, "%", new[] { 50, 65, 75, 85 }, "지금 창을 반투명으로 만들 때의 진하기예요. 작을수록 많이 비쳐요.");
            On("화면 고정 쓰기", "기능.pin", true, "찍은 그림을 화면 맨 위에 고정해요. 드래그로 옮기고, 휠로 크기를 바꾸고, 두 번 눌러 닫아요.");
            Do("문서 인식 항목", "정하기", Static("DocumentCards", "Configure"), "캡처에서 8번 문서 인식을 고르면 여기서 정한 항목을 읽어 명함함에 저장해요.");
            Do("명함함", "열기", Static("DocumentCards", "Open"), "이 PC에 저장한 계약서·견적서 항목을 봐요.");
            Do("캡처 기록", "열기", Static("CaptureHistoryForm", "OpenOrFocus"), "척척을 켠 동안 찍은 캡처를 봐요(최근 100개).");
            Do("창 배치 저장", "열기", Run("OpenWindowLayouts"), "지금 창들의 자리를 저장해 두고 한 번에 되돌려요.");
            if (R.Flag(Const("VisualFx", "KeyCaptureCard"), false)) On("캡처 직후 썸네일 카드 (예전 방식)", Const("VisualFx", "KeyCaptureCard"), false, "'찍은 뒤 작은 미리보기'와 하는 일이 거의 같아요. 끄면 이 줄은 다음부터 안 보여요.");

            Page(list, "문구 · 클립보드", "clipboard", "자주 쓰는 글과 복사 기록을 다뤄요", "clip");
            Do("문구 고치기", "열기", Run("DashShowTab", 1), "저장한 문구를 표에서 한꺼번에 고쳐요. 하나만 고칠 때는 퀵휠의 문구 목록에서 연필을 누르세요.");
            On("복사 기록 모아 두기", Const("SmartClipboard", "RecordKey"), false, "복사한 글을 이 PC 안에 모아 여러 개를 골라 붙여요. 암호처럼 보이는 글은 남기지 않아요. 끄면 모아 둔 기록도 지워요.");
            On("문구 넣은 뒤 원래 복사한 글 되살리기", "클립보드되돌리기", true, "문구를 넣느라 바뀐 복사 내용을 원래대로 돌려놔요.");
            more = true;
            On("한글·영문 상태 맞추기", "문장입력상태맞춤", true, "넣는 글에 맞춰 한/영 상태를 바꿔서 글자가 이상하게 들어가지 않게 해요.");
            On("붙일 때 줄바꿈 정리", Const("PasteClean", "TidyKey"), true, "서식 떼고 붙여 넣을 때 빈 줄 여러 개는 하나로, 줄 끝 빈칸은 지워요.");
            Do("빠른 실행 고치기", "열기", Run("DashShowTab", 2), "자주 여는 파일·폴더·프로그램 목록을 고쳐요.");
            Do("문장 그룹 편집", "열기", delegate { Dialog(() => R.Call(R.T("PhraseGroups"), "Edit", R.Get(main, "Phrases"))); }, "문구를 묶음으로 나눠요.");

            Page(list, "매크로", "macro", "녹화한 동작을 안전하게 돌려요", "macro");
            Do("매크로 고치기", "열기", Run("DashShowTab", 4), "녹화한 매크로를 고치고, 반복과 단축키를 정해요.");
            On("녹화 뒤 이름 묻기", "녹화뒤이름묻기", true, "녹화가 끝나면 이름을 적고 바로 퀵 휠에 올릴 수 있어요.");
            On("내가 움직이면 잠깐 멈추기", "매크로사람우선", true, "내가 마우스·키보드를 쓰는 동안 기다렸다가, 1.5초 쉬면 이어서 해요.");
            On("정한 앱 창이 없으면 멈추기", "매크로창없으면멈춤", true, "앱 이름을 정한 매크로가 엉뚱한 창을 누르지 않게 해요.");
            On("실행 전 3초 동안 동작 보여 주기", "매크로미리보기", false, "매크로가 할 일을 미리 보고 Esc로 멈출 수 있어요.");
            One("끝나는 소리", "소리.매크로끝", "끄기", sounds, "매크로가 끝났을 때 나는 소리예요.");
            Do("정한 시각에 시작하기", "예약하기", Run("DashOpenPlan"), "매크로를 몇 분 뒤나 정한 시각에 시작하고 멈춰요.");
            more = true;
            On("녹화 중 테두리", "녹화빨간테두리", true, "녹화하는 동안 화면 가장자리에 빨간 테두리를 보여요.");
            On("녹화 중 누른 자리 번호", Const("ClickDots", "SettingKey"), true, "누른 자리에 번호 점이 보여요. 캡처에는 안 찍혀요.");
            On("누름·뗌을 한 줄로", Const("ClickMerge", "SettingKey"), false, "새 녹화의 '누름'과 '뗌'을 클릭 한 줄로 저장해요. [저장]하면 이미 만든 매크로도 바꿀지 물어봐요."); Then(Const("ClickMerge", "SettingKey"), "0", delegate(string v) { if (v == "1") main.BeginInvoke((Action)delegate { R.Call(main, "OfferLeftClicks"); }); });
            On("한 단계씩 실행", "매크로단계실행", false, "키를 누를 때마다 한 동작씩 해요. 처음 만든 매크로를 확인할 때 좋아요.");
            On("그림 설명서 만들기", Const("MacroGuide", "SettingKey"), false, "매크로를 돌릴 때 단계마다 화면을 찍어 순서 설명서로 남겨요. 화면이 그대로 찍히니 남에게 주기 전에 확인하세요.");
            Folder("그림 설명서 폴더", Const("MacroGuide", "FolderKey"), () => (string)R.Call(R.T("MacroGuide"), "Folder"), "그림 설명서를 저장할 폴더예요.");
            On("무작위로 쉬기", "매크로무작위쉼", false, "반복 사이에 아래 두 값 가운데에서 쉬어요.");
            Number("가장 짧게 쉬기", "매크로최소쉼", 300, 0, 60000, "ms", new[] { 100, 300, 500, 1000 }, "무작위로 쉴 때 가장 짧은 시간이에요. 1000ms가 1초예요.");
            Number("가장 길게 쉬기", "매크로최대쉼", 800, 0, 60000, "ms", new[] { 500, 800, 1500, 3000 }, "무작위로 쉴 때 가장 긴 시간이에요. 1000ms가 1초예요.");
            Number("동작 사이 간격", "매크로최소간격", 0, 0, 1000, "ms", new[] { 0, 50, 100, 150 }, "느린 PC에서 순서가 꼬이면 50~150으로 올려 보세요. 0이면 녹화한 그대로예요.");
            On("조건 맞으면 자동 실행", "매크로조건사용", false, "정한 조건이 되면 매크로가 혼자 시작해요.");
            Do("자동 실행 조건", "정하기", delegate { Dialog(() => R.Call(R.T("MacroCondition"), "Edit", R.Call(main, "PackageMacros"), Run("RefreshConditional"))); }, "어떤 창이 뜨면 어떤 매크로를 시작할지 정해요.");
            Do("화면에 보이면 자동 누르기", "열기", Run("OpenAutoPress"), "정한 창에 정한 버튼이나 글자가 보이면 척척이 대신 눌러요.");
            On("목록에 아이콘", "매크로아이콘보이기", true, "매크로 목록에 아이콘을 보여요.");
            Do("실행 기록", "보기", delegate { Dialog(() => R.Call(R.T("MacroRunLog"), "CreateViewer")); }, "매크로가 언제 잘 돌았는지 봐요.");
            Do("내보내기", "파일로 저장", delegate { WithOwner("PackageDialog", false); }, "매크로를 파일 하나로 저장해요.");
            Do("가져오기", "파일 고르기", delegate { WithOwner("PackageDialog", true); }, "저장해 둔 매크로 파일을 불러와요. 지금 매크로를 바꾸기 전에 물어봐요.");
            if (R.Flag(Const("AutoHelper", "KeyOn"), false)) On("원 안 세모 자동 도우미 (예전 기능)", Const("AutoHelper", "KeyOn"), false, "화면에서 ▶ 모양을 찾아 눌러요. 끄면 이 줄은 다음부터 안 보여요.");

            Page(list, "날짜 · 금액", "effects", "날짜와 금액이 들어가는 모양을 정해요", "keys");
            Func<string, string> date = v => (string)R.Call(main, "SafeDate", v);
            Words("날짜 모양", "날짜모양", "yyyy. M. d.", new[] { "yyyy. M. d.", "yyyy. M. d.(ddd)", "yyyy년 M월 d일", "yyyy-MM-dd", "yyyy.MM.dd" }, date, "yyyy 연도 · M 월 · d 일 · MM/dd 두 자리 · ddd 요일", "날짜 넣기를 쓸 때 들어가는 모양이에요.");
            Words("금액 모양", "금액모양", "금{숫자}원(금{한글}원)", new[] { "금{숫자}원(금{한글}원)", "{숫자}원(금{한글}원)", "금{한글}원", "금{한글}원정(₩{숫자})" }, v => v.Replace("{숫자}", "1,500,000").Replace("{한글}", Il() ? "일백오십만" : "백오십만"), "{숫자}에는 1,500,000이, {한글}에는 백오십만이 들어가요.", "금액 넣기를 쓸 때 들어가는 모양이에요.");
            // 거의 같은 두 칸을 하나로: 켜져 있는 쪽이 보이고, 끄면 둘 다 꺼져요
            On("'일백·일천'처럼 일 붙이기", R.Flag("금액넣기일자동", true) || !R.Flag("금액일붙이기", false) ? "금액넣기일자동" : "금액일붙이기", R.Flag("금액넣기일자동", true) || !R.Flag("금액일붙이기", false), "금액을 한글로 적을 때 '일백만', '일천'처럼 '일'을 붙여요.");
            more = true;
            Words("날짜와 시각 모양", "날짜시각모양", "yyyy. M. d. HH:mm", new[] { "yyyy. M. d. HH:mm", "yyyy-MM-dd HH:mm", "yyyy년 M월 d일 tt h:mm" }, date, "HH 시 · mm 분 · tt 오전/오후 · h 12시간", "날짜와 시각을 같이 넣을 때의 모양이에요.");
            On("날짜 계산기", Work("date_calc"), true, "날짜 차이와 근무일을 세는 창을 단축키로 열어요.");
            On("근무일에서 공휴일 빼기", "등록공휴일제외", true, "등록한 공휴일은 근무일로 세지 않아요.");
            Do("공휴일 목록", "고치기", delegate { Dialog(() => New("HolidayEditForm")); }, "근무일 계산에서 뺄 날을 적어요.");
            On("단위 바꾸기", Work("unit_convert"), true, "전력, 전선 단면적, 원·만원·억원 단위를 바꾸는 창을 단축키로 열어요.");
            On("공문·내역서 틀", Work("template_fill"), true, "정해 둔 틀의 빈칸을 채워 넣는 창을 단축키로 열어요.");
            Do("틀 편집", "열기", delegate { Dialog(() => New("TemplateEditForm")); }, "공문·내역서 틀을 고쳐요.");
            Do("합계 검산", "열기", Static("SumCheckForm", "Open"), "엑셀 합계가 맞는지 살펴보고 검사본을 만들어요. 원본은 읽기만 해요.");

            Page(list, "화면 모양", "effects", "밝기와 색, 움직임을 골라요", "look");
            One("밝기", "화면.모드", Const("Theme", "DefaultMode"), Names("Theme", "ModeNames"), "밝게 · 어둡게 · Windows 설정 따라. [저장]하면 바뀌어요.");
            One("대표 색", "화면.색", Const("Theme", "DefaultColor"), Names("PhoneUi.Look", "ColorNames"), "버튼·스위치·고른 칸 색이에요.");
            One("글자 크기", "화면.글자", "보통", Names("PhoneUi.Look", "SizeNames"), "목록과 홈 글자가 같이 커져요.");
            Show("움직임", () => new[] { "없음", "조금", "보통" }[Motion()] + "  ▾", delegate { int now = Motion(); Menu(new[] { 2, 1, 0 }.Select(i => new Choice { Text = new[] { "없음 (가장 빠르게)", "조금 (끝남·실패 같은 알림만)", "보통" }[i], On = i == now, Do = delegate { SetMotion(i); } })); }, "여러 개로 나뉘어 있던 움직임을 한 줄로 모았어요. 척척이 느리면 '없음'을 고르세요.");
            On("둥근 알림", Const("VisualFx", "KeyIslandToast"), false, "화면 위쪽 가운데에 둥근 모양으로 짧은 알림을 띄워요.");
            On("글자 뽑는 중 표시", Const("VisualFx", "KeyOcrLaser"), true, "글자를 뽑는 동안 고른 곳 위로 선이 지나가요.");
            On("매크로 도는 중 테두리 빛", Const("VisualFx", "KeyMacroNeon"), false, "매크로가 도는 동안 화면 가장자리가 은은하게 빛나요.");
            more = true;
            On("창 크기 고정", Const("MainForm", "FixedWindowKey"), false, "척척 창의 크기가 바뀌지 않게 해요.");
            Do("화면 위젯", "정하기", Run("DashOpenWidgetSettings"), "화면 구석의 작은 바나 화면 끝 서랍을 켜고 자리를 정해요.");
            Do("홈에 보일 기능", "고르기", Tiles, "홈에 어떤 기능을 보일지 골라요.");

            Page(list, "시작 · 알림", "alarms", "켤 때와 알림이 어떻게 보일지 정해요", "start");
            On("컴퓨터를 켜면 자동으로 켜기", KBoot, false, "윈도우를 켤 때마다 척척이 조용히 켜져요. [저장]을 눌러야 적용돼요."); Then(KBoot, "0", v => R.Call(R.T("Boot"), "Set", v == "1"), () => (bool)R.Call(R.T("Boot"), "IsOn") ? "1" : "0");
            On("마지막에 쓴 화면 열기", "마지막화면열기", true, "끄면 켤 때 항상 홈부터 보여요.");
            One("알림 소리", "소리.알림", "별표", sounds, "알림이 뜰 때 나는 소리예요. '끄기'를 고르면 조용해요.");
            On("매크로 도는 동안 알림 쉬기", "매크로중부가쉬기", true, "알림 창이 매크로 클릭을 가로채지 않게, 끝난 뒤에 띄워요.");
            Named("Win+N 눌렀을 때", Const("NotifyKeyOverride", "Key"), Const("NotifyKeyOverride", "Mine"), new[] { Const("NotifyKeyOverride", "Mine"), Const("NotifyKeyOverride", "AsWindows"), Const("NotifyKeyOverride", "Ignore") }, new[] { "척척 알리미", "Windows 알림 창", "아무것도 안 하기" }, "Win+N을 눌렀을 때 무엇을 열지 정해요. 척척이 켜져 있을 때만 바뀌어요."); Then(Const("NotifyKeyOverride", "Key"), Const("NotifyKeyOverride", "Mine"), delegate { R.Call(main, "SyncNotifyKey"); });
            more = true;
            Do("알리미 목록", "열기", Run("DashShowTab", 3), "정한 시각에 알려 줄 일을 적어요.");
            Number("다시 알림 간격", "다시알림분", 5, 1, 60, "분", new[] { 3, 5, 10, 30 }, "'다시 알려 줘'를 눌렀을 때 몇 분 뒤에 또 알릴지 정해요.");
            Do("컴퓨터 끄기 예약", "열기", Static("PowerForm", "Open"), "정한 시각에 컴퓨터를 꺼요. 끄기 전 60초 동안 취소할 수 있어요.");
            On("트레이에 자주 쓰는 3개", "트레이자주쓰는", true, "시계 옆 메뉴 맨 위에 많이 쓴 기능이 ★로 나와요.");
            On("Windows 키 길게 눌러 단축키 보기", "윈도우키안내", (bool)R.Get(main, "showWinGuide"), "Windows 키를 길게 누르면 단축키 모음이 떠요.");
            On("화면 꺼짐 방지", KAwake, false, "켜 둔 동안 화면이 꺼지거나 절전되지 않아요. 척척을 끝내면 원래대로예요."); Then(KAwake, "0", v => R.Call(main, "SetKeepAwake", v == "1"), () => (bool)R.Get(R.T("KeepAwake"), "On") ? "1" : "0");
            On("꺼짐 방지 중 화면 켜 두기", "꺼짐방지.화면", true, "끄면 컴퓨터는 안 자고 화면만 꺼져요.");
            Do("꺼진 프로그램 다시 켜기", "열기", Static("ReviveForm", "Open"), "늘 켜 둬야 하는 프로그램이 꺼지면 다시 켜요.");
            On("사용 기록 남기기", "일일사용기록", true, "하루에 단축키를 몇 번 썼는지만 세어요. 내용은 남기지 않아요.");
            Do("사용 기록 보기", "보기", delegate { Dialog(() => R.Call(R.T("DailyUsage"), "CreateViewer")); }, "날마다 어떤 기능을 몇 번 썼는지 봐요.");
            On("오래된 기록 정리", "기록자동정리", true, "척척을 켤 때 오래된 실행 기록과 오류 기록을 정리해요.");
            Do("쓸 기능 고르기", "고르기", delegate { R.Call(main, "ShowFeatureSwitch", new object[] { null }); R.Call(view, "Rebuild"); }, "안 쓰는 기능을 꺼요. 저장한 문구와 매크로는 그대로 남아요.");
            foreach (string[] x in new[] { new[] { "KeyClip", "복사한 내용에 맞는 기능 추천 (예전 기능)" }, new[] { "KeyBeginner", "초보자 모드 (예전 기능)" } }) if (R.Flag(Const("Extras4", x[0]), false)) On(x[1], Const("Extras4", x[0]), false, "지금 켜져 있어서 보여요. 끄면 이 줄은 다음부터 안 보여요.");

            Page(list, "단축키 · 백업", "backup", "키를 바꾸고, 설정을 안전하게 지켜요", "backup");
            Do("단축키 모두 보고 바꾸기", "열기", Run("DashOpenKeys"), "모든 단축키를 한곳에서 보고 바꿔요. 겹치면 알려 줘요.");
            On("자동 보관", "자동보관", true, "설정·문구·매크로를 저장할 때마다 따로 남겨 둬요.");
            Do("예전으로 되돌리기", "날짜 고르기", Run("OpenAutoKeep", main), "자동 보관한 날짜를 골라 되돌려요. 바꾸기 직전 자료도 남겨 둬요.");
            Do("다른 PC로 옮기기", "파일로 저장", MoveFix.AskSave, "설정·문구·매크로·퀵휠 배치·빠른 실행·알리미를 파일 하나로 저장해요. 그 파일을 다른 PC에서 불러오면 똑같아져요.");
            Do("다른 PC에서 불러오기", "파일 고르기", MoveFix.AskLoad, "옮기기 파일을 불러와요. 지금 내용은 먼저 보관하고, 척척이 다시 켜져요.");
            Do("지난 설정 그대로 불러오기", "찾기", delegate
            {
                var l = MoveFix.Olds().Take(8).Select(o => new Choice { Text = o.Text, Do = delegate { MoveFix.Tell(delegate { MoveFix.LoadFolder(o.Dir); }); } }).ToList();
                l.Add(new Choice { Text = l.Count == 0 ? "찾은 것이 없어요. 폴더 직접 고르기…" : "폴더 직접 고르기…", Do = Safe(delegate { using (var d = new FolderBrowserDialog { Description = "예전에 쓰던 척척 폴더를 골라 주세요" }) if (d.ShowDialog(main) == DialogResult.OK) MoveFix.Tell(delegate { MoveFix.LoadFolder(d.SelectedPath); }); }) }); Menu(l);
            }, "예전 척척 폴더에서 설정·문구·매크로·퀵휠 배치를 그대로 가져와요. 새 폴더에서 처음 켤 때도 한 번 물어봐요. 예전 폴더는 그대로 둬요.");
            more = true;
            Number("보관 개수", "자동보관.최근", 30, 1, 100, "개", new[] { 10, 30, 50, 100 }, "최근에 바꾼 것을 이 개수만큼 남겨요.");
            Number("날짜별 보관", "자동보관.날짜", 14, 1, 90, "일", new[] { 7, 14, 30, 90 }, "척척을 켠 날마다 한 번씩, 이 날수만큼 남겨요.");
            On("겹치면 빈 키 추천", "빈키추천", true, "단축키가 겹치면 안 겹치는 키를 바로 골라 줘요.");
            Do("설정 폴더 열기", "열기", delegate { Open((string)R.Get(R.T("Store"), "Dir")); }, "설정이 저장된 폴더를 열어요.");
            Do("처음 안내 다시 보기", "보기", Run("ShowWelcome"), "처음 켰을 때의 안내를 다시 봐요.");
            Do("척척 다시 시작", "다시 시작", delegate { if ((bool)R.Call(view, "Settle")) R.Call(main, "Restart"); }, "척척을 껐다가 다시 켜요.");
            Do("예전 설정 창 그대로 열기", "열기", delegate { keepOld = true; try { R.Call(main, "DashOpenGeneral"); } finally { keepOld = false; } }, "여기 안 보이는 드문 설정(움직임 하나씩, 편의 도우미, 예전 퀵휠 꾸미기)은 예전 창에 그대로 있어요.");
            return list;
        }

        static string CenterId() { return (string)R.Call(R.T("QuickWheel"), "LoadCenter"); }
        static string Center(string id) { object i = R.Call(main, "ResolveQuickWheelItem", id); if (i == null) return null; return id == "key:smart_clip" ? "클립보드" : id == "key:phrase_pick" ? "문구" : id == "key:macro_pick" ? "매크로" : R.Str(i, "ShortTitle"); }

        static bool Il() { return R.Flag("금액넣기일자동", true) || R.Flag("금액일붙이기", false); }
        static void MirrorIl(object d) { if (Pending(d, "금액넣기일자동") && !R.Flag("금액넣기일자동", true) && R.Flag("금액일붙이기", false)) Put("금액일붙이기", "0", "0"); }

        static void Keep()
        {
            string now = R.Setting("캡처보관", "계속");
            Menu(Names("CaptureKeep", "Names").Select(v => new Choice { Text = v, On = v == now, Do = delegate
            {
                int days = (int)R.Call(R.T("CaptureKeep"), "DaysOf", v); string dir = (string)R.Call(R.T("CaptureForm"), "CaptureDir"); Action sweep = null;
                if (days > 0)
                {
                    int n = ((ICollection)R.Call(R.T("CaptureKeep"), "Old", dir, days, DateTime.Now)).Count;
                    if (n > 0) { if (!Yes(days + "일보다 오래된 척척 캡처 " + n + "장이 [저장]을 누를 때 휴지통으로 가요.\n휴지통에서 다시 꺼낼 수 있어요. 이렇게 할까요?", "캡처 보관 기간")) return; sweep = delegate { R.Call(R.T("CaptureKeep"), "Sweep", dir, days, DateTime.Now); }; }
                }
                Put("캡처보관", "계속", v); Later("sweep", sweep);
            } }));
        }

        // ───── 움직임 한 줄: 보통 · 조금 · 없음 ─────
        static readonly string[] Few = { "done", "ring", "find", "ripple", "flag", "delete", "filesave", "copycheck", "pause", "keyshake", "stopmark", "resultbars", "countbar", "delayring", "clickmark" };
        static int Motion() { return !R.Flag("움직임.전체", true) || R.Flag(Const("Motion", "LightKey"), false) ? 0 : R.Setting(KCalm, "").Length > 0 ? 1 : 2; }
        static void SetMotion(int to)
        {
            if (to == Motion()) return;
            string light = Const("Motion", "LightKey"); string[] ids = ((IEnumerable)R.Get(R.T("Motion"), "Effects")).Cast<object>().Select(e => R.Str(e, "Id")).ToArray();
            if (to == 0) { Put("움직임.전체", "1", "0"); return; }
            Put("움직임.전체", "1", "1"); if (R.Flag(light, false)) Put(light, "0", "0");
            string old = R.Setting(KCalm, "");
            if (to == 1 && old.Length == 0)
            {
                Put(KCalm, "", "끔:" + string.Join(",", ids.Where(i => !R.Flag("움직임." + i, true)).ToArray()));   // 하나씩 꺼 둔 것을 기억했다가 '보통'에서 되돌려요
                foreach (string i in ids) if (!Few.Contains(i) && R.Flag("움직임." + i, true)) Put("움직임." + i, "1", "0");
            }
            if (to == 2 && old.Length > 0)
            {
                string[] off = old.Substring(2).Split(','); foreach (string i in ids) { bool on = !off.Contains(i); if (R.Flag("움직임." + i, true) != on) Put("움직임." + i, "1", on ? "1" : "0"); }
                Put(KCalm, "", "");
            }
        }

        // ───── 홈에 보일 기능 ─────
        static void Tiles()
        {
            R.Call(main, "EnsureMainUi"); Func<string, Color> pal = n => (Color)R.Get(R.T("DashPal"), n); 
            var rows = new List<string[]> { new[] { "단축키 같이 보이기", "화면.단축키칩", "1" }, new[] { "'처음이세요?' 안내 카드", "화면.처음카드", "0" } };
            foreach (object g in (IEnumerable)R.Get(main, "guides")) rows.Add(new[] { R.Str(g, "Title"), "화면.타일." + R.Str(g, "Title"), (bool)R.Get(g, "DefaultOff") ? "0" : "1" });
            using (var f = new Form { Text = "홈에 보일 기능", FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent, AutoScaleMode = AutoScaleMode.None, Font = (Font)R.Call(R.T("Theme"), "Font", 10f), BackColor = pal("Card"), ForeColor = pal("Ink"), ClientSize = new Size(S(380), S(560)) })
            {
                var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(S(16), S(12), S(8), S(8)) }; var boxes = new List<CheckBox>();
                foreach (string[] r in rows) { var c = new CheckBox { Text = r[0], UseMnemonic = false, Checked = R.Flag(r[1], r[2] == "1"), Tag = r, AutoSize = true, Margin = new Padding(0, S(3), 0, S(3)) }; boxes.Add(c); flow.Controls.Add(c); }
                var bar = new Panel { Dock = DockStyle.Bottom, Height = S(56) };
                var ok = (Button)R.Call(R.T("Ui"), "MainButton", "정하기", new Rectangle(S(264), S(10), S(100), S(36))); var no = (Button)R.Call(R.T("Ui"), "SubButton", "취소", new Rectangle(S(164), S(10), S(90), S(36)));
                ok.DialogResult = DialogResult.OK; no.DialogResult = DialogResult.Cancel; bar.Controls.AddRange(new Control[] { no, ok }); f.Controls.Add(flow); f.Controls.Add(bar); f.AcceptButton = ok; f.CancelButton = no; R.Call(R.T("Soft"), "Skin", f);
                if (f.ShowDialog(main) == DialogResult.OK) foreach (CheckBox c in boxes) { var r = (string[])c.Tag; if (c.Checked != R.Flag(r[1], r[2] == "1")) Put(r[1], r[2], c.Checked ? "1" : "0"); }
            }
        }

        // ───── 예전 설정 창 → 새 화면 ─────
        static readonly int[] To = { 2, 3, 1, 4, 6, 6, 5 };   // 문장·매크로·화면·날짜금액·알리미·일반·꾸미기
        static readonly HashSet<object> olds = new HashSet<object>();
        static bool Wanted(Form f) { return !olds.Contains(f) && !keepOld; }
        static bool KeysOpen(Form f) { var h = R.Get(f, "editorHost") as Control; return ((ListBox)R.Get(f, "navigation")).SelectedIndex == 5 && h != null && R.Get(f, "editorPage") != null && !Hidden(h); }
        static readonly MethodInfo state = typeof(Control).GetMethod("GetState", All, null, new[] { typeof(int) }, null);
        static bool Hidden(Control c) { return !(bool)state.Invoke(c, new object[] { 2 }); }   // 창이 뜨기 전에도 그 칸 자체가 숨겨졌는지
        internal static void Forward(Form f)
        {
            if (f == null || f.IsDisposed || f == forwarding) return;
            if (keepOld) olds.Add(f);
            if (!Wanted(f) || KeysOpen(f)) return;
            int g = ((ListBox)R.Get(f, "navigation")).SelectedIndex; if (g < 0) return;
            forwarding = f; Cloak(f.Handle, true); f.DialogResult = DialogResult.Cancel;
            main.BeginInvoke((Action)delegate { try { forwarding = null; Go(To[Math.Min(g, To.Length - 1)]); } catch (Exception e) { R.Log("설정 넘기기 " + e.Message); } });
        }
        internal static void Go(int group)
        {
            if (!main.Visible) R.Call(main, "ShowMain");
            object shell = R.Get(main, "dash"); R.Call(shell, "ShowPage", (int)R.Get(shell, "PSettings"));
            object g = ((IList)groups)[group]; R.Set(view, "sel", group); R.Set(view, "helpTitle", R.Str(g, "Name")); R.Set(view, "help", R.Str(g, "Blurb")); R.Set(view, "helpIllust", R.Str(g, "Illust")); R.Call(view, "Rebuild");
        }

        // 넘길 창이 잠깐 번쩍 보이지 않게, 켜지는 순간 가려 둬요(내 화면 쪽 창만 봐요)
        delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
        static HookProc hook; static IntPtr hookId;
        static IntPtr Hooked(int code, IntPtr w, IntPtr l)
        {
            if (code == 5)
                try
                {
                    var f = Control.FromHandle(w) as Form;
                    if (f != null && f.GetType().Name == "SettingsForm" && f == R.Get(main, "settingsWindow") && !olds.Contains(f) && f != forwarding)
                    {
                        if (keepOld) olds.Add(f);
                        else if (!KeysOpen(f)) { Cloak(w, true); main.BeginInvoke((Action)delegate { try { Forward(f); } catch (Exception e) { Cloak(w, false); R.Log("설정 넘기기 " + e.Message); } }); }
                    }
                }
                catch { }
            return CallNextHookEx(hookId, code, w, l);
        }
        static void Cloak(IntPtr h, bool on) { int v = on ? 1 : 0; try { DwmSetWindowAttribute(h, 13, ref v, 4); } catch { } }
        [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern IntPtr GetFocus();
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int size);
    }
}
