# Good first issues (CheokCheok Helper)

Each item points at real code. [Open an issue](https://github.com/bbangmioppa/cheokcheok/issues) before you start so two people do not do the same work.

## 1. Add an ellipse tool to the capture editor

- Where: `CaptureEdit.cs` (`enum Tool { Box, Arrow, Number }`)
- Task: Add a fourth tool that draws a red ellipse by dragging, with its button and hint text.
- Done when: the shape appears on screen and in the copied and saved picture, and Ctrl+Z removes it.

## 2. Check the full path before restarting a closed program

- Where: `KeepRun.cs` (`Process.GetProcessesByName`)
- Task: Today a different program with the same file name counts as "still running". Compare the executable path, and treat processes whose path cannot be read as running.
- Done when: two programs with the same name in different folders are told apart.

## 3. Rename the settings folder from `data_share` to `data`

- Where: `CheokCheok.cs` (`DataName`)
- Task: Rename it and move an existing `data_share` folder once, without overwriting anything.
- Done when: old settings still load after the update.

## 4. Move `CaptureKeep` into its own file

- Where: `CheokCheok.cs` (about 14,000 lines), `build.bat`
- Task: Cut the class into `CaptureKeep.cs` and add the file to the build script. No behaviour change.
- Done when: the build and tests give the same result as before.

## 5. Translate the in-app help to English

- Where: `CheokHelp.cs`
- Task: Start with one group of help entries and propose a simple way to switch language.
- Done when: one group can be shown in English and Korean stays the default.

## 6. Close test windows before the test process exits

- Where: `test/t_find_guide.ps1`
- Task: This test sometimes ends with a strange exit code after reporting zero failures, because windows are still open.
- Done when: 20 runs in a row exit with 0.

## 7. Quiet the "never assigned" compiler warnings

- Where: `AutoPress.cs`, `ClickDots.cs`, `ImageFind.cs`, `HomeBoard.cs`
- Task: Give the test-only fields explicit default values.
- Done when: `build.bat` prints no CS0649 warnings and tests still pass.

## 8. Add danger words for another language

- Where: `AutoPress.cs` (`AutoPressSafety.Words`)
- Task: The block list has Korean and English words. Add another language you know, with tests for false positives.
- Done when: new words are blocked and ordinary window titles are not.

---

## 한국어 요약

1. 캡처 편집 창에 타원 도구 넣기
2. 꺼진 프로그램 다시 켜기에서 전체 경로로 확인하기
3. 설정 폴더 이름 data_share → data (기존 설정 옮기기)
4. CaptureKeep 클래스를 새 파일로 나누기
5. 앱 안 도움말 영어 번역 시작하기
6. t_find_guide 시험이 창을 닫고 끝나게 고치기
7. 컴파일러 경고 줄이기
8. 자동 누르기 위험 낱말에 다른 언어 보태기
