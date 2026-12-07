# Contributing to CheokCheok Helper

Thanks for looking. Small, focused contributions are the easiest to review. Issues and pull requests in English or Korean are both fine.

## Reporting a problem

[Open an issue](https://github.com/bbangmioppa/cheokcheok/issues) with: what you did, what you expected, what happened, and your Windows version. Please do not attach files or screenshots that contain personal information.

## Sending a pull request

1. Keep one pull request to one fix, feature or translation.
2. Build with `build.bat` and make sure there are no errors.
3. Run the tests (below) and say in the description what you ran and what you checked by hand.
4. Do not add NuGet packages, SDK requirements, an installer, an administrator-rights requirement, or network code.

## Build

```bat
build.bat                 rem creates CheokCheok.exe
build.bat other.exe       rem different output name
```

The script uses only the C# compiler in `%WINDIR%\Microsoft.NET`. Some "field is never assigned" warnings are expected (test hooks). Check the output for `error` lines.

## Tests

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File test\run_all.ps1
```

It builds the test programs, then runs the `.ps1` tests on a hidden desktop. It does not send real mouse or keyboard input. Build `CheokCheok.exe` first.

One comparison inside `test\t_new_sum.ps1` checks the sum checker against a separate program that is not part of this repository. It prints a Korean "skipped" line (`건너뜀`) and the rest of the test still runs.

## Code style

- C# WinForms on .NET Framework 4.
- **C# 5 syntax only.** The bundled `csc.exe` is old: no string interpolation (`$"..."`), no `?.`, no `nameof`, no expression-bodied members.
- Follow the style of the file you are editing. Comments are mostly in Korean; English comments are welcome.
- If you add a `.cs` file, add it to every build script that lists source files.
- Anything that clicks or types for the user must keep the "human first" rule: wait while the person is using the mouse or keyboard, and be easy to stop.

---

## 한국어 요약

- 문제 제보: 한 일, 기대한 것, 실제로 일어난 일, Windows 버전을 적어 주세요. 개인정보가 든 파일이나 캡처는 올리지 마세요.
- 코드 제안(Pull Request): 한 번에 하나만 담고, `build.bat`으로 만들어지는지와 시험 결과를 적어 주세요.
- C# 5 문법만 쓸 수 있어요. 외부 패키지·설치 프로그램·관리자 권한·인터넷 연결 코드는 넣지 않아요.
- 시험은 `test\run_all.ps1` 하나로 돌려요. 먼저 `build.bat`을 실행하세요.
