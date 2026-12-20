// 버튼 올림 효과 4종(12/19 황금 조합): 물결 채우기 · 살짝 들림 · 아이콘 통통 · 아래 줄 쓱
// 대시보드 버튼(Dash.cs DashButton)과 같은 움직임을 설정 창·보조 창의 모든 둥근 버튼(Soft.Style)에도 입혀요.
// 마우스를 올린 순간에만 0.26초 움직이고 멈춰요(타이머는 Anim 시계 하나를 같이 써요 · 쉬는 동안 CPU 0).
// 설정 › 움직임 고르기에서 '버튼 올림 효과 4종'이나 '모든 움직임'을 끄면 예전 모양(올리면 색만 바뀜+빛 스침)으로 돌아가요.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace CheokCheok
{
    internal sealed class BtnFx
    {
        internal const string Id = "btnhover";
        internal float Wave, Alpha, Lift, Line, Icon;   // 0~1 · 물결 퍼짐 / 물결 진하기 / 들림 / 줄 길이 / 아이콘 통통
        internal Point Origin;                          // 마우스가 올라온 자리(물결이 여기서 퍼져요)

        internal bool Any { get { return Wave > 0f || Alpha > 0f || Lift > 0f || Line > 0f || Icon > 0f; } }

        // 효과가 켜져 있고 버튼이 충분히 클 때만(작은 버튼은 예전 모양 그대로)
        internal static bool Usable(Button b) { return b.Height >= 26 && !SystemInformation.HighContrast && Anim.Can(Id); }
        static int Room { get { return Math.Max(2, DashPal.S(2)); } }   // 들릴 자리(쉴 때도 위를 이만큼 비워 둬요)

        internal void Enter(Button b)
        {
            Origin = b.PointToClient(Cursor.Position);
            float w0 = Wave, l0 = Lift, n0 = Line;
            Anim.Run(b, Id, 260, delegate(float t)
            {
                Wave = w0 + (1f - w0) * t; Alpha = 1f;
                Lift = l0 + (1f - l0) * t; Line = n0 + (1f - n0) * t;
                Icon = (float)Math.Sin(t * Math.PI);
                b.Invalidate();
            });
        }

        internal void Leave(Button b)
        {
            float a0 = Alpha, l0 = Lift, n0 = Line, i0 = Icon;
            Anim.Run(b, Id, 150, delegate(float t)
            {
                float left = 1f - t;
                Alpha = a0 * left; Lift = l0 * left; Line = n0 * left; Icon = i0 * left;
                b.Invalidate();
            }, delegate { Reset(); b.Invalidate(); });
        }

        internal void Reset() { Wave = Alpha = Lift = Line = Icon = 0f; }

        // 버튼 한 면(바탕+아이콘+글)을 그려서 돌려줘요 · 기존 PhoneUi.CButton.Draw 를 그대로 써서 글자 모양은 같아요
        static Bitmap Face(Button b, Size sz, Color back, Soft.ButtonLook look, string icon, bool down, bool on, bool white, float iconLift)
        {
            Bitmap bmp = new Bitmap(sz.Width, sz.Height);
            using (Graphics bg = Graphics.FromImage(bmp))
                PhoneUi.CButton.Draw(bg, sz, back, look.Fill, look.Ink, look.IconInk, b.Text, b.Font, icon, down && b.Enabled, b.Focused, on, white, -1f, 40, iconLift);
            return bmp;
        }

        internal void Paint(Graphics g, Button b, Soft.ButtonLook rest, Soft.ButtonLook hov, Color back, string icon, bool down, bool on, bool white)
        {
            int room = Room;
            Size sz = new Size(b.Width, Math.Max(4, b.Height - room));
            bool live = b.Enabled;
            float lift = live ? room * Lift : 0f;
            float bump = live ? DashPal.S(2) * Icon : 0f;
            int dy = room - (int)Math.Round(lift);
            float radius = sz.Height / 4f;
            g.Clear(back);
            using (Bitmap face = Face(b, sz, back, rest, icon, down, on, white, bump))
            {
                using (Graphics fg = Graphics.FromImage(face))
                {
                    fg.SmoothingMode = SmoothingMode.AntiAlias;
                    if (live && Wave > 0.002f && Alpha > 0.002f)
                    {
                        // 올린 자리에서 퍼지는 물결: 올림 색으로 그린 면을 동그랗게 덮어요(가장자리는 부드럽게)
                        using (Bitmap lit = Face(b, sz, back, hov, icon, down, on, white, bump))
                        using (ImageAttributes ia = new ImageAttributes())
                        {
                            ColorMatrix m = new ColorMatrix(); m.Matrix33 = Math.Min(1f, Alpha);
                            ia.SetColorMatrix(m);
                            using (TextureBrush tb = new TextureBrush(lit, new Rectangle(0, 0, lit.Width, lit.Height), ia))
                            {
                                float ox = Origin.X, oy = Origin.Y - room;
                                float far = (float)Math.Sqrt(Math.Pow(Math.Max(ox, sz.Width - ox), 2) + Math.Pow(Math.Max(oy, sz.Height - oy), 2));
                                float rad = far * Math.Min(1f, Wave) + 1f;
                                fg.FillEllipse(tb, ox - rad, oy - rad, rad * 2, rad * 2);
                            }
                        }
                    }
                    if (live && Line > 0.01f && !on)
                    {
                        // 아래 줄 쓱: 왼쪽에서 오른쪽으로 그어져요
                        float length = (sz.Width - 2 * radius) * Math.Min(1f, Line);
                        float y = sz.Height - Math.Max(2, DashPal.S(2));
                        using (Pen pen = new Pen(Color.FromArgb(220, hov.Ink), Math.Max(1f, DashPal.S(1))))
                            fg.DrawLine(pen, radius, y, radius + length, y);
                    }
                }
                g.DrawImageUnscaled(face, 0, dy);
            }
            if (lift > 0.5f)
            {
                // 들렸을 때 아래에 드리우는 그림자(버튼 바깥 줄만)
                GraphicsState st = g.Save();
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath faceShape = PhoneUi.Look.Round(new RectangleF(0, dy, sz.Width, sz.Height), radius))
                using (GraphicsPath shadow = PhoneUi.Look.Round(new RectangleF(0, room, sz.Width, sz.Height), radius))
                using (SolidBrush sb = new SolidBrush(Color.FromArgb((int)(50 * Math.Min(1f, Lift)), Color.Black)))
                {
                    g.SetClip(faceShape, CombineMode.Exclude);
                    g.FillPath(sb, shadow);
                }
                g.Restore(st);
            }
        }
    }
}
