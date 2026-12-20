// 설정 › 일반 › 원형 퀵 휠 (후보판 20261219_quickwheel)
// 즐겨찾기 추가(고르기)·순서 바꾸기·빼기·기본값 되돌리기·지금 열어 보기.
// 12/19: 끌어서 놓기(목록 순서·휠 모양 그림의 칸·가운데 버튼), 8개씩 쪽 나누기(마우스 휠로 넘기기), 가운데 버튼에 기능 올리기.
// SettingsDraft와 연동돼 [저장]을 눌러야 파일에 남고, [취소]하면 원래 목록으로 돌아가요.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace CheokCheok
{
    public partial class MainForm
    {
        void AddQuickWheelSettings(SettingsForm f)
        {
            f.AddHeading("원형 퀵 휠", "",
                "마우스 둘레에 원형 메뉴를 띄워 자주 쓰는 단축키와 매크로를 바로 실행해요",
                "단축키를 다 외우기 어렵거나 마우스로 빠르게 고르고 싶을 때", true);
            f.AddNote("가운데를 누르면 기본으로 클립보드 기록이 열리고, 오른쪽 아래 압정을 누르면 휠이 화면에 고정돼요. 마우스 휠을 굴리면 다음 쪽으로 넘어가요.\n" +
                "[넣을 수 있는 기능]에서 원하는 기능을 휠 그림의 칸이나 가운데에 끌어 놓아요. 목록의 항목도 끌어서 순서를 바꿀 수 있어요.");
            AddCardShortcut(f, "quick_wheel", "원형 퀵 휠 열기", changeButton: true);
            f.Draft.Default(QuickWheel.KeyItems, QuickWheel.DefaultSerialized);
            f.Draft.Default(QuickWheel.KeyCenter, QuickWheel.DefaultCenter);
            f.AddControl(new QuickWheelEditorPanel(this, f.Draft, f.Tips));
        }

        internal sealed class QuickWheelEditorPanel : Panel
        {
            internal const string DragFormat = "CheokQuickWheelId";

            readonly MainForm owner;
            readonly SettingsDraft draft;
            readonly ToolTip tips;

            readonly Label pickerLabel;
            readonly ListBox picker;
            readonly Button addBtn;
            readonly Label favLabel;
            readonly ListBox favList;
            readonly Button upBtn;
            readonly Button downBtn;
            readonly Button removeBtn;
            readonly QuickWheelMap map;
            readonly Label pageLabel;
            readonly Button prevPageBtn;
            readonly Button nextPageBtn;
            readonly Button centerBtn;
            readonly Button centerResetBtn;
            readonly Label centerLabel;
            readonly Button resetBtn;
            readonly Button previewBtn;
            readonly Label statusLabel;

            readonly List<string> currentIds = new List<string>();
            readonly List<QuickWheelItem> availableItems = new List<QuickWheelItem>();
            string centerId;
            int mapPage;
            int dropIndex = -1;
            int armPick = -1, armFav = -1;
            Point armAt;

            internal IList<string> CurrentIds { get { return currentIds.AsReadOnly(); } }
            internal string CenterId { get { return centerId; } }
            internal int MapPage { get { return mapPage; } }
            internal int MapPages { get { return QuickWheel.PageCountOf(currentIds.Count + (currentIds.Count < QuickWheel.MaxItems ? 1 : 0)); } }
            internal ListBox PickerBox { get { return picker; } }
            internal ListBox FavoritesList { get { return favList; } }
            internal QuickWheelMap MapControl { get { return map; } }
            internal Button AddButton { get { return addBtn; } }
            internal Button UpButton { get { return upBtn; } }
            internal Button DownButton { get { return downBtn; } }
            internal Button RemoveButton { get { return removeBtn; } }
            internal Button ResetButton { get { return resetBtn; } }
            internal Button PreviewButton { get { return previewBtn; } }
            internal Button CenterButton { get { return centerBtn; } }
            internal Button CenterResetButton { get { return centerResetBtn; } }
            internal Button PrevPageButton { get { return prevPageBtn; } }
            internal Button NextPageButton { get { return nextPageBtn; } }
            internal Label StatusLabel { get { return statusLabel; } }
            internal Label CenterLabel { get { return centerLabel; } }
            internal Label PageLabel { get { return pageLabel; } }
            internal int DropIndex { get { return dropIndex; } }

            internal QuickWheelEditorPanel(MainForm owner, SettingsDraft draft, ToolTip tips)
            {
                this.owner = owner;
                this.draft = draft;
                this.tips = tips;

                float z = Theme.Zoom;
                BackColor = Theme.Back;
                ForeColor = Theme.Ink;
                Font = Theme.Font(9.5f * z);
                Margin = new Padding(0, 4, 0, 8);
                AccessibleName = "원형 퀵 휠 즐겨찾기 편집";

                pickerLabel = new Label
                {
                    Text = "넣을 수 있는 기능 (단축키 · 매크로) — 끌어서 아래 휠 그림에 놓거나, 두 번 눌러 추가해요",
                    Font = Theme.Bold(9.5f * z),
                    ForeColor = Theme.Ink,
                    BackColor = Color.Transparent,
                    AutoSize = false
                };

                picker = new ListBox
                {
                    DrawMode = DrawMode.OwnerDrawFixed,
                    ItemHeight = (int)Math.Round(26 * z),
                    BorderStyle = BorderStyle.FixedSingle,
                    IntegralHeight = false,
                    Font = Theme.Font(9.2f * z),
                    BackColor = Theme.Panel,
                    ForeColor = Theme.Ink,
                    AccessibleName = "퀵 휠에 추가할 항목"
                };
                picker.DrawItem += delegate(object s, DrawItemEventArgs e) { DrawRow(picker, e, false); };
                picker.SelectedIndexChanged += delegate { UpdateButtons(); };
                picker.DoubleClick += delegate { AddSelected(); };
                picker.MouseDown += delegate(object s, MouseEventArgs e) { armPick = e.Button == MouseButtons.Left ? picker.IndexFromPoint(e.Location) : -1; armAt = e.Location; };
                picker.MouseMove += delegate(object s, MouseEventArgs e)
                {
                    if (armPick < 0 || (e.Button & MouseButtons.Left) == 0 || !DragFar(armAt, e.Location)) return;
                    int i = armPick; armPick = -1;
                    if (i < availableItems.Count) picker.DoDragDrop(MakeData(availableItems[i].Id), DragDropEffects.Copy | DragDropEffects.Move);
                };
                picker.MouseUp += delegate { armPick = -1; };

                addBtn = Ui.MainButton("추가", new Rectangle(0, 0, (int)(74 * z), (int)(30 * z)));
                addBtn.Font = Theme.Bold(9.2f * z);
                addBtn.AccessibleName = "퀵 휠 즐겨찾기 추가";
                addBtn.Click += delegate { AddSelected(); };

                favLabel = new Label
                {
                    Text = "퀵 휠에 올린 순서 — 끌어서 자리를 바꿔요 (8개씩 한 쪽)",
                    Font = Theme.Bold(9.5f * z),
                    ForeColor = Theme.Ink,
                    BackColor = Color.Transparent,
                    AutoSize = false
                };

                favList = new ListBox
                {
                    DrawMode = DrawMode.OwnerDrawFixed,
                    ItemHeight = (int)Math.Round(28 * z),
                    BorderStyle = BorderStyle.FixedSingle,
                    IntegralHeight = false,
                    AllowDrop = true,
                    Font = Theme.Font(9.5f * z),
                    BackColor = Theme.Panel,
                    ForeColor = Theme.Ink,
                    AccessibleName = "퀵 휠 즐겨찾기 목록"
                };
                favList.DrawItem += delegate(object s, DrawItemEventArgs e) { DrawRow(favList, e, true); };
                favList.SelectedIndexChanged += delegate { UpdateButtons(); map.Invalidate(); };
                favList.MouseDown += delegate(object s, MouseEventArgs e) { armFav = e.Button == MouseButtons.Left ? favList.IndexFromPoint(e.Location) : -1; armAt = e.Location; };
                favList.MouseMove += delegate(object s, MouseEventArgs e)
                {
                    if (armFav < 0 || (e.Button & MouseButtons.Left) == 0 || !DragFar(armAt, e.Location)) return;
                    int i = armFav; armFav = -1;
                    if (i < currentIds.Count) favList.DoDragDrop(MakeData(currentIds[i]), DragDropEffects.Copy | DragDropEffects.Move);
                };
                favList.MouseUp += delegate { armFav = -1; };
                favList.DragEnter += OnFavDrag;
                favList.DragOver += OnFavDrag;
                favList.DragLeave += delegate { dropIndex = -1; favList.Invalidate(); };
                favList.DragDrop += delegate(object s, DragEventArgs e)
                {
                    string id = DraggedId(e);
                    int at = dropIndex >= 0 ? dropIndex : currentIds.Count;
                    dropIndex = -1;
                    if (id != null) DropOnFavorites(id, at);
                    favList.Invalidate();
                };

                upBtn = Ui.SubButton("위로", new Rectangle(0, 0, (int)(78 * z), (int)(30 * z)));
                upBtn.Font = Theme.Font(9f * z);
                upBtn.AccessibleName = "선택한 즐겨찾기 위로 옮기기";
                upBtn.Click += delegate { MoveSelected(-1); };

                downBtn = Ui.SubButton("아래로", new Rectangle(0, 0, (int)(78 * z), (int)(30 * z)));
                downBtn.Font = Theme.Font(9f * z);
                downBtn.AccessibleName = "선택한 즐겨찾기 아래로 옮기기";
                downBtn.Click += delegate { MoveSelected(1); };

                removeBtn = Ui.SubButton("빼기", new Rectangle(0, 0, (int)(78 * z), (int)(30 * z)));
                removeBtn.Font = Theme.Font(9f * z);
                removeBtn.AccessibleName = "선택한 즐겨찾기 빼기";
                removeBtn.Click += delegate { RemoveSelected(); };

                map = new QuickWheelMap(this);

                pageLabel = new Label { Font = Theme.Bold(9.2f * z), ForeColor = Theme.Ink, BackColor = Color.Transparent, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft };

                prevPageBtn = Ui.SubButton("‹ 이전 쪽", new Rectangle(0, 0, (int)(86 * z), (int)(30 * z)));
                prevPageBtn.Font = Theme.Font(9f * z);
                prevPageBtn.AccessibleName = "휠 그림 이전 쪽";
                prevPageBtn.Click += delegate { FlipMapPage(-1); };

                nextPageBtn = Ui.SubButton("다음 쪽 ›", new Rectangle(0, 0, (int)(86 * z), (int)(30 * z)));
                nextPageBtn.Font = Theme.Font(9f * z);
                nextPageBtn.AccessibleName = "휠 그림 다음 쪽";
                nextPageBtn.Click += delegate { FlipMapPage(1); };

                centerBtn = Ui.SubButton("고른 항목을 가운데로", new Rectangle(0, 0, (int)(170 * z), (int)(30 * z)));
                centerBtn.Font = Theme.Font(9f * z);
                centerBtn.AccessibleName = "선택한 즐겨찾기를 가운데 버튼으로";
                centerBtn.Click += delegate { CenterFromSelection(); };

                centerResetBtn = Ui.SubButton("가운데 기본값", new Rectangle(0, 0, (int)(150 * z), (int)(30 * z)));
                centerResetBtn.Font = Theme.Font(9f * z);
                centerResetBtn.AccessibleName = "가운데 버튼을 클립보드 기록으로 되돌리기";
                centerResetBtn.Click += delegate { CommitCenter(QuickWheel.DefaultCenter, "가운데 버튼을 클립보드 기록으로 되돌렸어요."); };

                centerLabel = new Label { Font = Theme.Font(8.8f * z), ForeColor = Theme.Readable(Theme.Sub, 4.6, Theme.Back), BackColor = Color.Transparent, AutoSize = false };

                resetBtn = Ui.SubButton("기본 즐겨찾기로", new Rectangle(0, 0, (int)(130 * z), (int)(30 * z)));
                resetBtn.Font = Theme.Font(9f * z);
                resetBtn.AccessibleName = "기본 즐겨찾기 목록으로 되돌리기";
                resetBtn.Click += delegate { ResetDefaults(); };

                previewBtn = Ui.SubButton("지금 열어 보기", new Rectangle(0, 0, (int)(122 * z), (int)(30 * z)));
                previewBtn.Font = Theme.Font(9f * z);
                previewBtn.AccessibleName = "원형 퀵 휠 지금 열어 보기";
                previewBtn.Click += delegate
                {
                    Point center = PointToScreen(new Point(Width / 2, Height / 2));
                    owner.OpenQuickWheelAt(center, true);
                };

                statusLabel = new Label
                {
                    Font = Theme.Font(8.8f * z),
                    ForeColor = Theme.Readable(Theme.Sub, 4.6, Theme.Back),
                    BackColor = Color.Transparent,
                    AutoSize = false
                };

                Controls.AddRange(new Control[]
                {
                    pickerLabel, picker, addBtn,
                    favLabel, favList,
                    upBtn, downBtn, removeBtn,
                    map, pageLabel, prevPageBtn, nextPageBtn, centerBtn, centerResetBtn, centerLabel,
                    resetBtn, previewBtn,
                    statusLabel
                });

                if (tips != null)
                {
                    tips.SetToolTip(picker, "퀵 휠에 올릴 단축키나 저장해 둔 매크로예요. 끌어서 휠 그림의 칸이나 가운데에 놓아요.");
                    tips.SetToolTip(addBtn, "고른 항목을 퀵 휠 즐겨찾기 맨 뒤에 올려요 (최대 " + QuickWheel.MaxItems + "개).");
                    tips.SetToolTip(favList, "위에서 아래 순서대로 12시 방향부터 시계 방향으로 퀵 휠에 놓여요. 항목을 끌어서 자리를 바꿔요. 8개를 넘으면 다음 쪽으로 이어져요.");
                    tips.SetToolTip(upBtn, "고른 항목을 한 칸 위로 옮겨요.");
                    tips.SetToolTip(downBtn, "고른 항목을 한 칸 아래로 옮겨요.");
                    tips.SetToolTip(removeBtn, "고른 항목을 퀵 휠에서 빼요 (최소 1개는 남아요).");
                    tips.SetToolTip(map, "퀵 휠을 그림으로 보여 줘요. 칸에 항목을 끌어다 놓으면 그 자리에 들어가고, 가운데 동그라미에 놓으면 가운데 버튼이 돼요.");
                    tips.SetToolTip(prevPageBtn, "휠 그림의 이전 쪽을 봐요 (그림 위에서 마우스 휠을 굴려도 돼요).");
                    tips.SetToolTip(nextPageBtn, "휠 그림의 다음 쪽을 봐요 (한 쪽은 8칸이에요).");
                    tips.SetToolTip(centerBtn, "목록에서 고른 항목을 가운데 버튼에 올려요. 가운데를 누르면 그 기능이 바로 실행돼요.");
                    tips.SetToolTip(centerResetBtn, "가운데 버튼을 클립보드 기록으로 되돌려요.");
                    tips.SetToolTip(resetBtn, "즐겨찾기 6개와 가운데 클립보드 기록으로 되돌려요.");
                    tips.SetToolTip(previewBtn, "지금 고른 목록으로 원형 퀵 휠을 화면에 띄워 확인해 봐요.");
                }

                LoadFromStore(null);

                Tag = (Action<int>)LayoutToWidth;
                LayoutToWidth(560);
            }

            static bool DragFar(Point a, Point b)
            {
                Size d = SystemInformation.DragSize;
                return Math.Abs(a.X - b.X) >= Math.Max(4, d.Width / 2) || Math.Abs(a.Y - b.Y) >= Math.Max(4, d.Height / 2);
            }

            internal static IDataObject MakeData(string id)
            {
                var data = new DataObject();
                data.SetData(DragFormat, id);
                return data;
            }

            internal static string DraggedId(DragEventArgs e)
            {
                if (e == null || e.Data == null || !e.Data.GetDataPresent(DragFormat)) return null;
                string id = e.Data.GetData(DragFormat) as string;
                return QuickWheel.IsValidId(id) ? id : null;
            }

            // 끌린 것을 받을 수 있는 곳이면 '옮기기'로 보여 줘요
            internal static void AcceptDrag(DragEventArgs e)
            {
                e.Effect = DraggedId(e) != null ? DragDropEffects.Move : DragDropEffects.None;
            }

            void OnFavDrag(object sender, DragEventArgs e)
            {
                AcceptDrag(e);
                int at = -1;
                if (e.Effect != DragDropEffects.None)
                {
                    int i = favList.IndexFromPoint(favList.PointToClient(new Point(e.X, e.Y)));
                    at = i < 0 ? currentIds.Count : i;
                }
                if (at != dropIndex) { dropIndex = at; favList.Invalidate(); }
            }

            void LayoutToWidth(int w)
            {
                float z = Theme.Zoom;
                int width = Math.Max((int)(340 * z), w);
                int gap = (int)Math.Round(8 * z);
                int btnH = (int)Math.Round(30 * z);
                int y = 2;

                BackColor = Theme.Back;
                ForeColor = Theme.Ink;
                picker.BackColor = Theme.Panel;
                picker.ForeColor = Theme.Ink;
                favList.BackColor = Theme.Panel;
                favList.ForeColor = Theme.Ink;
                statusLabel.ForeColor = Theme.Readable(Theme.Sub, 4.6, Theme.Back);
                centerLabel.ForeColor = statusLabel.ForeColor;

                pickerLabel.SetBounds(0, y, width, LabelH(pickerLabel, width));
                y = pickerLabel.Bottom + 4;

                int addW = Math.Max((int)Math.Round(74 * z), TextRenderer.MeasureText(addBtn.Text, addBtn.Font).Width + (int)(26 * z));
                int pickerW = Math.Max(140, width - addW - gap);
                picker.SetBounds(0, y, pickerW, (int)Math.Round(120 * z));
                addBtn.SetBounds(pickerW + gap, y, addW, btnH);
                y = picker.Bottom + gap + 2;

                favLabel.SetBounds(0, y, width, LabelH(favLabel, width));
                y = favLabel.Bottom + 4;

                int sideW = Math.Max((int)Math.Round(84 * z), TextRenderer.MeasureText("아래로", downBtn.Font).Width + (int)(28 * z));
                int listW = Math.Max(180, width - sideW - gap);
                int listH = (int)Math.Round(176 * z);
                favList.SetBounds(0, y, listW, listH);

                int sideX = listW + gap;
                upBtn.SetBounds(sideX, y, sideW, btnH);
                downBtn.SetBounds(sideX, y + btnH + 6, sideW, btnH);
                removeBtn.SetBounds(sideX, y + (btnH + 6) * 2, sideW, btnH);
                y = favList.Bottom + gap + 2;

                // 휠 그림 + 오른쪽(좁으면 아래) 쪽 넘기기·가운데 단추
                int mapS = (int)Math.Round(216 * z);
                int sideColW = Math.Max(150, width - mapS - gap);
                bool beside = sideColW >= (int)Math.Round(170 * z);
                map.SetBounds(0, y, mapS, mapS);
                int cx = beside ? mapS + gap : 0;
                int cw = beside ? sideColW : width;
                int cy = beside ? y : map.Bottom + gap;
                pageLabel.SetBounds(cx, cy, cw, btnH);
                cy = pageLabel.Bottom + 2;
                int pw = Math.Max((int)Math.Round(86 * z), TextRenderer.MeasureText(nextPageBtn.Text, nextPageBtn.Font).Width + (int)(24 * z));
                prevPageBtn.SetBounds(cx, cy, pw, btnH);
                nextPageBtn.SetBounds(cx + pw + gap, cy, pw, btnH);
                cy = prevPageBtn.Bottom + gap + 2;
                int cbW = Math.Min(cw, Math.Max((int)Math.Round(170 * z), TextRenderer.MeasureText(centerBtn.Text, centerBtn.Font).Width + (int)(26 * z)));
                centerBtn.SetBounds(cx, cy, cbW, btnH);
                cy = centerBtn.Bottom + 6;
                int crW = Math.Min(cw, Math.Max((int)Math.Round(150 * z), TextRenderer.MeasureText(centerResetBtn.Text, centerResetBtn.Font).Width + (int)(26 * z)));
                centerResetBtn.SetBounds(cx, cy, crW, btnH);
                cy = centerResetBtn.Bottom + 6;
                centerLabel.SetBounds(cx, cy, cw, LabelH(centerLabel, cw) + 4);
                y = Math.Max(map.Bottom, centerLabel.Bottom) + gap;

                int resetW = Math.Max((int)Math.Round(132 * z), TextRenderer.MeasureText(resetBtn.Text, resetBtn.Font).Width + (int)(26 * z));
                int prevW = Math.Max((int)Math.Round(124 * z), TextRenderer.MeasureText(previewBtn.Text, previewBtn.Font).Width + (int)(26 * z));
                if (resetW + gap + prevW <= width)
                {
                    resetBtn.SetBounds(0, y, resetW, btnH);
                    previewBtn.SetBounds(resetW + gap, y, prevW, btnH);
                    y += btnH + 6;
                }
                else
                {
                    resetBtn.SetBounds(0, y, Math.Min(width, resetW), btnH);
                    y += btnH + 6;
                    previewBtn.SetBounds(0, y, Math.Min(width, prevW), btnH);
                    y += btnH + 6;
                }

                int statusH = Math.Max((int)Math.Round(22 * z),
                    TextRenderer.MeasureText(statusLabel.Text, statusLabel.Font, new Size(width, 0), TextFormatFlags.WordBreak).Height + 4);
                statusLabel.SetBounds(0, y, width, statusH);
                Size = new Size(width, statusLabel.Bottom + 4);
            }

            static int LabelH(Label l, int width)
            {
                return Math.Max((int)Math.Round(20 * Theme.Zoom),
                    TextRenderer.MeasureText(l.Text, l.Font, new Size(Math.Max(40, width), 0), TextFormatFlags.WordBreak).Height + 2);
            }

            internal void LoadFromStore(string feedback)
            {
                currentIds.Clear();
                currentIds.AddRange(QuickWheel.LoadIds());
                centerId = owner.QuickWheelCenterItem().Id;
                RebuildLists(-1, feedback);
            }

            void CommitDraft(int selectIndex, string feedback)
            {
                string serialized = QuickWheel.Serialize(currentIds);
                if (draft != null) draft.Edit(delegate { Store.Set(QuickWheel.KeyItems, serialized); });
                else Store.Set(QuickWheel.KeyItems, serialized);
                owner.RefreshQuickWheelIfOpen();
                RebuildLists(selectIndex, feedback);
            }

            internal void CommitCenter(string id, string feedback)
            {
                centerId = id;
                if (draft != null) draft.Edit(delegate { Store.Set(QuickWheel.KeyCenter, id); });
                else Store.Set(QuickWheel.KeyCenter, id);
                owner.RefreshQuickWheelIfOpen();
                RebuildLists(favList.SelectedIndex, feedback);
            }

            void RebuildLists(int selectIndex, string feedback)
            {
                favList.BeginUpdate();
                favList.Items.Clear();
                for (int i = 0; i < currentIds.Count; i++)
                {
                    QuickWheelItem item = owner.ResolveQuickWheelItem(currentIds[i]);
                    string line = item != null ? ((i + 1) + ". " + item.ListDisplay) : ((i + 1) + ". " + currentIds[i]);
                    favList.Items.Add(line);
                }
                if (favList.Items.Count > 0)
                {
                    int idx = selectIndex >= 0 ? Math.Min(selectIndex, favList.Items.Count - 1) : 0;
                    favList.SelectedIndex = idx;
                }
                favList.EndUpdate();

                availableItems.Clear();
                picker.BeginUpdate();
                picker.Items.Clear();
                foreach (QuickWheelItem cand in owner.QuickWheelCatalog())
                {
                    if (currentIds.Contains(cand.Id)) continue;
                    availableItems.Add(cand);
                    picker.Items.Add(cand.ListDisplay);
                }
                if (picker.Items.Count > 0) picker.SelectedIndex = 0;
                picker.EndUpdate();

                if (mapPage >= MapPages) mapPage = MapPages - 1;
                if (mapPage < 0) mapPage = 0;
                RefreshMapTexts();

                string summary = "지금 " + currentIds.Count + " / " + QuickWheel.MaxItems + "개 · 위에서 아래 순서대로 12시 방향부터 시계 방향으로 놓이고, 8개가 넘으면 다음 쪽으로 이어져요. 8개 이하면 휠을 굴릴 때 다른 기능이 나와요.";
                statusLabel.Text = string.IsNullOrEmpty(feedback) ? summary : (feedback + " (" + currentIds.Count + " / " + QuickWheel.MaxItems + "개)");
                UpdateButtons();
                map.Invalidate();
                LayoutToWidth(Width > 0 ? Width : 560);
            }

            void RefreshMapTexts()
            {
                pageLabel.Text = "휠 그림 " + (mapPage + 1) + " / " + MapPages + "쪽 (한 쪽 8칸)";
                centerLabel.Text = "가운데 버튼: " + CenterItem.Title + " · 기능을 가운데로 끌어 놓아 바꿀 수 있어요.";
            }

            void UpdateButtons()
            {
                int idx = favList.SelectedIndex;
                addBtn.Enabled = availableItems.Count > 0 && currentIds.Count < QuickWheel.MaxItems && picker.SelectedIndex >= 0;
                upBtn.Enabled = idx > 0;
                downBtn.Enabled = idx >= 0 && idx < currentIds.Count - 1;
                removeBtn.Enabled = idx >= 0 && currentIds.Count > QuickWheel.MinItems;
                prevPageBtn.Enabled = nextPageBtn.Enabled = MapPages > 1;
                centerBtn.Enabled = idx >= 0 && idx < currentIds.Count && currentIds[idx] != centerId;
                centerResetBtn.Enabled = centerId != null;
            }

            internal bool SelectAvailableById(string id)
            {
                for (int i = 0; i < availableItems.Count; i++)
                {
                    if (availableItems[i].Id == id)
                    {
                        picker.SelectedIndex = i;
                        UpdateButtons();
                        return true;
                    }
                }
                return false;
            }

            internal void AddSelected()
            {
                if (picker.SelectedIndex < 0 || picker.SelectedIndex >= availableItems.Count) return;
                string id = availableItems[picker.SelectedIndex].Id;
                string msg;
                List<string> next = QuickWheel.AddId(currentIds, id, out msg);
                if (next.Count == currentIds.Count) { statusLabel.Text = msg; return; }
                currentIds.Clear();
                currentIds.AddRange(next);
                CommitDraft(currentIds.Count - 1, msg);
            }

            internal void MoveSelected(int delta)
            {
                int idx = favList.SelectedIndex;
                int nextIdx;
                List<string> next = QuickWheel.MoveId(currentIds, idx, delta, out nextIdx);
                if (nextIdx == idx) return;
                currentIds.Clear();
                currentIds.AddRange(next);
                CommitDraft(nextIdx, delta < 0 ? "한 칸 위로 옮겼어요." : "한 칸 아래로 옮겼어요.");
            }

            internal void RemoveSelected()
            {
                int idx = favList.SelectedIndex;
                string msg;
                List<string> next = QuickWheel.RemoveAt(currentIds, idx, out msg);
                if (next.Count == currentIds.Count) { statusLabel.Text = msg; return; }
                currentIds.Clear();
                currentIds.AddRange(next);
                CommitDraft(Math.Min(idx, currentIds.Count - 1), msg);
            }

            internal void ResetDefaults()
            {
                currentIds.Clear();
                currentIds.AddRange(QuickWheel.DefaultIds);
                centerId = QuickWheel.DefaultCenter;
                if (draft != null) draft.Edit(delegate { Store.Set(QuickWheel.KeyCenter, centerId); });
                else Store.Set(QuickWheel.KeyCenter, centerId);
                CommitDraft(0, "기본 즐겨찾기 6개와 가운데 클립보드 기록으로 되돌렸어요.");
            }

            // ── 끌어서 놓기(시험에서도 이 함수들을 그대로 불러요) ──

            // 목록의 index 번째 자리에 놓기(이미 있으면 그 자리로 옮기기)
            internal void DropOnFavorites(string id, int index)
            {
                string msg;
                List<string> next = QuickWheel.PlaceAt(currentIds, id, index, out msg);
                if (next.SequenceEqual(currentIds)) { statusLabel.Text = msg; return; }
                currentIds.Clear();
                currentIds.AddRange(next);
                CommitDraft(Math.Max(0, currentIds.IndexOf(id)), msg);
            }

            // 휠 그림의 칸(지금 쪽 slot 번째)에 놓기
            internal void DropOnSlot(string id, int slot)
            {
                DropOnFavorites(id, mapPage * QuickWheel.PageSize + slot);
            }

            // 가운데 동그라미에 놓기: 그 기능이 가운데 버튼이 돼요
            internal void DropOnCenter(string id)
            {
                if (!QuickWheel.IsValidId(id)) { statusLabel.Text = "가운데에 놓을 수 없는 항목이에요."; return; }
                QuickWheelItem it = owner.ResolveQuickWheelItem(id);
                CommitCenter(id, "가운데 버튼을 '" + (it == null ? id : it.Title) + "'(으)로 바꿨어요.");
            }

            internal void CenterFromSelection()
            {
                int idx = favList.SelectedIndex;
                if (idx < 0 || idx >= currentIds.Count) { statusLabel.Text = "먼저 가운데에 올릴 항목을 목록에서 골라 주세요."; return; }
                DropOnCenter(currentIds[idx]);
            }

            internal void FlipMapPage(int dir)
            {
                int n = MapPages;
                if (n <= 1 || dir == 0) return;
                mapPage = ((mapPage + (dir > 0 ? 1 : -1)) % n + n) % n;
                RefreshMapTexts();
                map.Invalidate();
                LayoutToWidth(Width > 0 ? Width : 560);
            }

            internal QuickWheelItem ItemAtSlot(int slot)
            {
                int idx = mapPage * QuickWheel.PageSize + slot;
                return idx >= 0 && idx < currentIds.Count ? owner.ResolveQuickWheelItem(currentIds[idx]) : null;
            }

            internal string IdAtSlot(int slot)
            {
                int idx = mapPage * QuickWheel.PageSize + slot;
                return idx >= 0 && idx < currentIds.Count ? currentIds[idx] : null;
            }

            internal QuickWheelItem CenterItem { get { return owner.ResolveQuickWheelItem(centerId) ?? owner.ResolveQuickWheelItem(QuickWheel.DefaultCenter); } }

            internal void SelectSlot(int slot)
            {
                int idx = mapPage * QuickWheel.PageSize + slot;
                if (idx >= 0 && idx < favList.Items.Count) favList.SelectedIndex = idx;
            }

            internal bool IsSlotSelected(int slot)
            {
                int idx = mapPage * QuickWheel.PageSize + slot;
                return idx >= 0 && idx < currentIds.Count && idx == favList.SelectedIndex;
            }

            void DrawRow(ListBox box, DrawItemEventArgs e, bool withDropLine)
            {
                if (e.Index < 0 || e.Index >= box.Items.Count) return;
                bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                Color bg = selected ? Theme.AccentSoft : Theme.Panel;
                Color fg = selected ? Theme.AccentText : Theme.Ink;
                using (var br = new SolidBrush(bg)) e.Graphics.FillRectangle(br, e.Bounds);
                if (selected)
                {
                    using (var bar = new SolidBrush(Theme.Accent))
                        e.Graphics.FillRectangle(bar, e.Bounds.Left, e.Bounds.Top + 2, 3, Math.Max(4, e.Bounds.Height - 4));
                }
                string text = box.Items[e.Index].ToString();
                Rectangle r = new Rectangle(e.Bounds.Left + 8, e.Bounds.Top, Math.Max(20, e.Bounds.Width - 12), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, text, selected ? Theme.Bold(9.3f * Theme.Zoom) : box.Font, r, fg,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                using (var sep = new Pen(Theme.Line))
                    e.Graphics.DrawLine(sep, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                // 끌어서 놓을 자리 표시선
                if (withDropLine && dropIndex >= 0 && (e.Index == dropIndex || (dropIndex >= box.Items.Count && e.Index == box.Items.Count - 1)))
                {
                    int ly = e.Index == dropIndex ? e.Bounds.Top + 1 : e.Bounds.Bottom - 2;
                    using (var lp = new Pen(Theme.Accent, 3f)) e.Graphics.DrawLine(lp, e.Bounds.Left, ly, e.Bounds.Right, ly);
                }
            }
        }

        // 휠 모양 그림: 지금 쪽의 8칸과 가운데 동그라미. 항목을 끌어다 놓는 자리예요(칸 = 그 자리, 가운데 = 가운데 버튼).
        internal sealed class QuickWheelMap : Control
        {
            readonly QuickWheelEditorPanel host;
            int hoverSlot = -1;
            bool hoverHub;
            int dropSlot = -1;
            bool dropHub;
            int armSlot = -1;
            Point armAt;

            internal QuickWheelMap(QuickWheelEditorPanel host)
            {
                this.host = host;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                AllowDrop = true;
                TabStop = false;
                AccessibleName = "퀵 휠 그림 (끌어서 놓는 자리)";
                AccessibleDescription = "칸에 항목을 끌어다 놓으면 그 자리에 들어가고, 가운데에 놓으면 가운데 버튼이 돼요.";
            }

            internal int HoverSlot { get { return hoverSlot; } }
            internal int DropSlot { get { return dropSlot; } }
            internal bool DropHub { get { return dropHub; } }

            float OuterR { get { return Math.Min(Width, Height) / 2f - 3f; } }
            float InnerR { get { return OuterR * 0.30f; } }
            PointF Mid { get { return new PointF(Width / 2f, Height / 2f); } }

            internal bool IsHubHit(Point p)
            {
                float dx = p.X - Mid.X, dy = p.Y - Mid.Y;
                return dx * dx + dy * dy <= InnerR * InnerR;
            }

            // 칸 번호(0~7). 12시 방향이 0번이고 시계 방향이에요(실제 퀵 휠과 같아요)
            internal int HitSlot(Point p)
            {
                double dx = p.X - Mid.X, dy = p.Y - Mid.Y;
                double dist = Math.Sqrt(dx * dx + dy * dy);
                if (dist <= InnerR || dist > OuterR) return -1;
                double sweep = 360.0 / QuickWheel.PageSize;
                double start0 = -90.0 - sweep / 2.0;
                double ang = Math.Atan2(dy, dx) * 180.0 / Math.PI;
                double rel = ((ang - start0) % 360.0 + 360.0) % 360.0;
                int idx = (int)(rel / sweep);
                return Math.Max(0, Math.Min(QuickWheel.PageSize - 1, idx));
            }

            internal Point SlotPoint(int slot)
            {
                double sweep = 360.0 / QuickWheel.PageSize;
                double rad = (-90.0 + slot * sweep) * Math.PI / 180.0;
                double r = (InnerR + OuterR) / 2.0;
                return new Point((int)Math.Round(Mid.X + Math.Cos(rad) * r), (int)Math.Round(Mid.Y + Math.Sin(rad) * r));
            }

            internal Point HubPoint { get { return new Point((int)Mid.X, (int)Mid.Y); } }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left) return;
                int s = HitSlot(e.Location);
                armSlot = (s >= 0 && host.IdAtSlot(s) != null) ? s : -1;
                armAt = e.Location;
                if (s >= 0) host.SelectSlot(s);
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (armSlot >= 0 && (e.Button & MouseButtons.Left) != 0)
                {
                    Size d = SystemInformation.DragSize;
                    if (Math.Abs(e.X - armAt.X) >= Math.Max(4, d.Width / 2) || Math.Abs(e.Y - armAt.Y) >= Math.Max(4, d.Height / 2))
                    {
                        string id = host.IdAtSlot(armSlot);
                        armSlot = -1;
                        if (id != null) DoDragDrop(QuickWheelEditorPanel.MakeData(id), DragDropEffects.Copy | DragDropEffects.Move);
                        return;
                    }
                }
                bool hub = IsHubHit(e.Location);
                int slot = hub ? -1 : HitSlot(e.Location);
                if (hub != hoverHub || slot != hoverSlot) { hoverHub = hub; hoverSlot = slot; Invalidate(); }
            }

            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); armSlot = -1; }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                if (hoverHub || hoverSlot >= 0) { hoverHub = false; hoverSlot = -1; Invalidate(); }
            }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                base.OnMouseWheel(e);
                if (e.Delta != 0) host.FlipMapPage(e.Delta < 0 ? 1 : -1);
            }

            protected override void OnDragEnter(DragEventArgs e) { base.OnDragEnter(e); UpdateDrop(e); }
            protected override void OnDragOver(DragEventArgs e) { base.OnDragOver(e); UpdateDrop(e); }
            protected override void OnDragLeave(EventArgs e) { base.OnDragLeave(e); ClearDrop(); }

            void UpdateDrop(DragEventArgs e)
            {
                QuickWheelEditorPanel.AcceptDrag(e);
                int slot = -1; bool hub = false;
                if (e.Effect != DragDropEffects.None)
                {
                    Point p = PointToClient(new Point(e.X, e.Y));
                    hub = IsHubHit(p);
                    slot = hub ? -1 : HitSlot(p);
                    if (!hub && slot < 0) e.Effect = DragDropEffects.None;
                }
                if (slot != dropSlot || hub != dropHub) { dropSlot = slot; dropHub = hub; Invalidate(); }
            }

            void ClearDrop()
            {
                if (dropSlot >= 0 || dropHub) { dropSlot = -1; dropHub = false; Invalidate(); }
            }

            protected override void OnDragDrop(DragEventArgs e)
            {
                base.OnDragDrop(e);
                string id = QuickWheelEditorPanel.DraggedId(e);
                int slot = dropSlot; bool hub = dropHub;
                ClearDrop();
                if (id == null) return;
                if (hub) host.DropOnCenter(id);
                else if (slot >= 0) host.DropOnSlot(id, slot);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(Theme.Back);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                float R = OuterR, r = InnerR, z = Theme.Zoom;
                PointF m = Mid;
                RectangleF outer = new RectangleF(m.X - R, m.Y - R, R * 2, R * 2);
                RectangleF inner = new RectangleF(m.X - r, m.Y - r, r * 2, r * 2);
                float sweep = 360f / QuickWheel.PageSize;

                for (int i = 0; i < QuickWheel.PageSize; i++)
                {
                    float start = -90f - sweep / 2f + i * sweep;
                    QuickWheelItem item = host.ItemAtSlot(i);
                    bool target = i == dropSlot;
                    bool hot = i == hoverSlot;
                    bool sel = host.IsSlotSelected(i);
                    using (var path = new GraphicsPath())
                    {
                        path.AddArc(outer, start, sweep);
                        path.AddArc(inner, start + sweep, -sweep);
                        path.CloseFigure();
                        Color fill = target ? Theme.AccentSoft : (sel ? Theme.AccentSoft : (item == null ? Theme.Back : Theme.Panel));
                        using (var br = new SolidBrush(fill)) g.FillPath(br, path);
                        using (var pen = new Pen(target ? Theme.Accent : (hot || sel ? Theme.Accent : Theme.Line), target ? 2.4f : (sel ? 1.8f : 1f)))
                        {
                            if (item == null && !target) pen.DashStyle = DashStyle.Dot;
                            g.DrawPath(pen, path);
                        }
                    }
                    Point c = SlotPoint(i);
                    string text = item != null ? item.ShortTitle : "+";
                    Color ink = (target || sel) ? Theme.AccentText : (item == null ? Theme.Readable(Theme.Sub, 3.2, Theme.Back) : Theme.Ink);
                    using (Font f = (item != null && (hot || sel)) ? Theme.Bold(8.2f * z) : Theme.Font(8.2f * z))
                    using (var br = new SolidBrush(ink))
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    {
                        float bw = 58f * z, bh = 20f * z;
                        g.DrawString(text, f, br, new RectangleF(c.X - bw / 2f, c.Y - bh / 2f, bw, bh), sf);
                    }
                }

                // 가운데 동그라미
                QuickWheelItem center = host.CenterItem;
                bool hubOn = dropHub || hoverHub;
                using (var br = new SolidBrush(hubOn ? Theme.AccentSoft : Theme.Panel)) g.FillEllipse(br, inner);
                using (var pen = new Pen(hubOn ? Theme.Accent : Theme.Line, dropHub ? 2.4f : 1.4f)) g.DrawEllipse(pen, inner);
                string hubText = center.ShortTitle;
                using (Font f = Theme.Bold(8.2f * z))
                using (var br = new SolidBrush(hubOn ? Theme.AccentText : Theme.Ink))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                {
                    g.DrawString(hubText, f, br, new RectangleF(m.X - r + 2, m.Y - 11f * z, r * 2 - 4, 22f * z), sf);
                }
            }
        }
    }
}
