// 매크로 예약 '알림만' 설계 시험 (가짜 시계·가짜 저장·가짜 시작 · 실제 입력 없음)
// 앞선 독립 검토에서 막힌 항목을 먼저 시험으로 만들었어요:
//  A. 예약은 스스로 재생하지 않음(사람이 오래 손을 떼고 있어도) → 검토3-3(유휴 판정 뒤 버튼 풀림) 경로 자체가 없음
//  B. 시작은 알림을 눌렀을 때 한 번만, 일반 실행(PlayMacro)과 같은 길로 → 정리 전송·훅 차단 같은 새 입력 코드가 없음(검토3-1·2)
//  C. 잠금·절전·꺼짐으로 늦으면 30분 안엔 알림만, 넘으면 놓침 기록
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CheokCheok;

internal static class ScheduleTests
{
    static int passed;
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("FAIL " + name);
        passed++;
        Console.WriteLine("PASS " + name);
    }

    [STAThread]
    static int Main()
    {
        using (var file = new System.IO.StreamWriter(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "schedule-results.log")))
        {
            Console.SetOut(file);
            try { Run(); Console.WriteLine("ALL PASS " + passed); return 0; }
            catch (Exception ex) { Console.WriteLine(ex); return 1; }
        }
    }

    sealed class Fake
    {
        internal DateTime Now;
        internal MacroSchedule Saved;
        internal string Status = "";
        internal bool FailStore;
        internal readonly List<string> Notices = new List<string>();
        internal readonly List<int> Started = new List<int>();
        internal int NoticeCloses;
        internal bool CanStart = true;
        internal bool SlotEmpty;
        internal ScheduleRunner Runner;

        internal Fake(DateTime now, MacroSchedule plan)
        {
            Now = now;
            Saved = plan;
            Runner = new ScheduleRunner
            {
                Now = delegate { return Now; },
                Store = delegate(MacroSchedule p, string s) { if (FailStore) return false; Saved = p; Status = s; return true; },
                ShowNotice = delegate(string text) { Notices.Add(text); },
                CloseNotice = delegate { NoticeCloses++; },
                SlotName = delegate(int slot) { return SlotEmpty ? null : "M" + (slot + 1) + " 시험"; },
                CanStart = delegate(int slot) { return CanStart; },
                Start = delegate(int slot) { Started.Add(slot); },
                Tell = delegate(string text) { Status = "tell:" + text; }
            };
            Runner.Load(plan, "");
        }
        internal void Pass(TimeSpan span, TimeSpan step)
        {
            DateTime end = Now + span;
            while (Now < end) { Now += step; Runner.Tick(); }
        }
    }

    static void Run()
    {
        var start = new DateTime(2026, 12, 7, 9, 0, 0);   // 월요일

        // ── 저장 형식
        var plan = new MacroSchedule { Slot = 2, Days = 0, Next = start };
        var round = MacroSchedule.Parse(plan.Serialize());
        Check(round != null && round.Slot == 2 && round.Next == start && round.Enabled, "저장 왕복");
        Check(MacroSchedule.Parse("bad") == null && MacroSchedule.Parse("10|0|" + start.Ticks + "|1") == null &&
            MacroSchedule.Parse("1|128|" + start.Ticks + "|1") == null && MacroSchedule.Parse("1|0|-5|1") == null &&
            MacroSchedule.Parse("1|0|" + start.Ticks + "|2") == null, "잘못된 저장은 읽지 않음(닫힘)");
        var weekly = new MacroSchedule { Slot = 0, Days = 1 << (int)DayOfWeek.Monday, Next = start };
        Check(weekly.NextAfter(start) == start.AddDays(7), "매주 → 다음 주");
        Check(weekly.NextAfter(start.AddDays(20)) == start.AddDays(21), "놓친 날은 한꺼번에 되풀이 안 함");
        Check(plan.NextAfter(start) == DateTime.MinValue, "한 번 예약은 한 번만");

        // ── 남은 시간 표시(초 단위)
        Check(MacroSchedule.StatusLine(plan, start.AddSeconds(-61)) == "다음 알림 09:00 · 남은 시간 1분 1초", "초 단위 남은 시간");
        Check(MacroSchedule.StatusLine(plan, start.AddDays(-1).AddSeconds(-1)) == "다음 알림 12-07 09:00 · 남은 시간 1일 0분 1초", "다른 날 표시");
        Check(MacroSchedule.StatusLine(plan, start).EndsWith("알림 중") && MacroSchedule.StatusLine(null, start) == "예약 없음", "음수 없음·예약 없음");
        Check(("척척 도우미 · " + MacroSchedule.StatusLine(weekly, start.AddDays(-6.5))).Length < 64, "트레이 글 64자 미만");

        // ── A. 사람이 오래 손을 떼도 스스로 시작하지 않음
        var f = new Fake(start.AddMinutes(-1), new MacroSchedule { Slot = 1, Days = 0, Next = start });
        f.Pass(TimeSpan.FromMinutes(1), TimeSpan.FromSeconds(1));
        Check(f.Notices.Count == 1 && f.Notices[0].Contains("M2 시험") && f.Notices[0].Contains("09:00"), "제시간에 알림 한 번");
        Check(f.Started.Count == 0, "알림만 띄우고 시작은 안 함");
        f.Pass(TimeSpan.FromHours(3), TimeSpan.FromSeconds(1));
        Check(f.Started.Count == 0 && f.Notices.Count == 1, "3시간 손 뗌에도 자동 시작·알림 반복 없음");
        Check(f.NoticeCloses >= 1 && f.Status.Contains("건너뛰"), "30분 답 없으면 알림 닫고 건너뜀 기록");
        Check(f.Saved.Next == DateTime.MinValue, "알림 순간 저장이 다음 회차로 넘어가 다시 켜도 또 안 뜸");
        f.Runner.ClickStart();
        Check(f.Started.Count == 0, "닫힌 알림의 시작은 무시");

        // ── B. 누르면 한 번만, 일반 실행과 같은 길
        f = new Fake(start.AddSeconds(-2), new MacroSchedule { Slot = 4, Days = 127, Next = start });
        f.Pass(TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(1));
        f.Runner.ClickStart();
        f.Runner.ClickStart();
        Check(f.Started.Count == 1 && f.Started[0] == 4, "누르면 그 칸 한 번만 시작");
        Check(f.Saved.Next == start.AddDays(1), "매일 → 내일 같은 시각");
        f.Pass(TimeSpan.FromHours(2), TimeSpan.FromSeconds(5));
        Check(f.Started.Count == 1 && f.Notices.Count == 1, "시작 뒤 같은 회차 알림 다시 없음");

        f = new Fake(start.AddSeconds(-1), new MacroSchedule { Slot = 0, Days = 0, Next = start });
        f.Pass(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1));
        f.CanStart = false;
        f.Runner.ClickStart();
        Check(f.Started.Count == 0 && f.Status.StartsWith("tell:"), "다른 매크로 실행·녹화 중이면 시작 안 하고 알려 줌");

        f = new Fake(start.AddSeconds(-1), new MacroSchedule { Slot = 0, Days = 0, Next = start });
        f.Pass(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1));
        f.Runner.ClickSkip();
        f.Runner.ClickStart();
        Check(f.Started.Count == 0 && f.Status.Contains("건너뛰"), "건너뛰기 뒤 시작 무시");

        f = new Fake(start.AddSeconds(-1), new MacroSchedule { Slot = 0, Days = 0, Next = start });
        f.SlotEmpty = true;
        f.Pass(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1));
        Check(f.Notices.Count == 0 && f.Started.Count == 0 && f.Status.Contains("비어"), "빈 매크로 칸이면 알림 대신 기록");

        // ── C. 늦게 본 예약(잠금·절전·꺼짐)
        f = new Fake(start.AddMinutes(20), new MacroSchedule { Slot = 0, Days = 0, Next = start });
        f.Runner.Tick();
        Check(f.Notices.Count == 1 && f.Notices[0].Contains("20분 지남") && f.Started.Count == 0, "30분 안 늦음 = 늦었다고 알림만");
        f = new Fake(start.AddHours(5), new MacroSchedule { Slot = 0, Days = 127, Next = start });
        f.Runner.Tick();
        Check(f.Notices.Count == 0 && f.Status.Contains("놓쳤") && f.Saved.Next == start.AddDays(1), "30분 넘게 늦음 = 놓침 기록·다음 회차");
        f = new Fake(start.AddMinutes(-5), new MacroSchedule { Slot = 0, Days = 0, Next = start });
        f.Now = start.AddMinutes(40);   // 절전으로 시계가 건너뜀
        f.Runner.Tick();
        Check(f.Notices.Count == 0 && f.Started.Count == 0 && f.Status.Contains("놓쳤"), "절전 뒤 시계 건너뜀 = 시작 없음");
        f = new Fake(start.AddMinutes(-5), new MacroSchedule { Slot = 0, Days = 0, Next = start, Enabled = false });
        f.Pass(TimeSpan.FromMinutes(10), TimeSpan.FromSeconds(1));
        Check(f.Notices.Count == 0, "꺼 둔 예약은 알림 없음");

        // ── 저장 실패 = 같은 회차 되풀이 막음
        f = new Fake(start.AddSeconds(-1), new MacroSchedule { Slot = 0, Days = 127, Next = start });
        f.FailStore = true;
        f.Pass(TimeSpan.FromMinutes(5), TimeSpan.FromSeconds(1));
        Check(f.Notices.Count <= 1 && f.Started.Count == 0, "저장 실패해도 알림 되풀이·자동 시작 없음");

        // ── 알림 창: 초점을 빼앗지 않음(숨은 데스크톱)
        int clicks = 0, skips = 0;
        using (var notice = new ScheduleNoticeForm("09:00 예약 · M1 시험", delegate { clicks++; }, delegate { skips++; }))
        {
            notice.CreateControl();
            Check(notice.NoActivate, "알림 창은 WS_EX_NOACTIVATE·ShowWithoutActivation");
            notice.PressStart();
            notice.PressStart();
            Check(clicks == 1 && skips == 0, "알림 창 시작 버튼은 한 번만");
        }
        // 예약 창(가짜 자료)
        using (var form = new MacroScheduleForm(plan, new MacroBook(), delegate { return "시험"; }, delegate { return true; }, delegate { return true; }))
        {
            form.CreateControl();
            Check(form.Text == "매크로 예약", "예약 창 열림");
        }
    }
}
