# CheokCheok Helper

A Windows tray utility for repetitive office work: text snippets, screenshots, macros and small tools in one program. It builds with the compiler that already ships with Windows: no SDK, no NuGet packages, no installer, no administrator rights.

**The user interface is currently Korean only.** Translation help is very welcome.

## Screenshots

All pictures use made-up data.

![Main window](docs/screenshots/home.png)

![Capture editor](docs/screenshots/capture-editor.png)

![Auto-click rule list](docs/screenshots/auto-click.png)

![Sum check result](docs/screenshots/sum-check.png)

## Features

- **Text:** saved snippets inserted by hotkey, quick launcher, quick memo, templates with blanks to fill
- **Screen:** region capture, pin a capture on screen, long scrolling capture, recording to GIF/MP4/AVI, text extraction with Windows OCR, a small annotation editor (box, arrow, number)
- **Automation:** record and replay keyboard and mouse macros, repeat a macro over the rows of an `.xlsx` or CSV file, click when a given picture or word appears, reminders
- **Windows:** save and restore window layouts, keep the screen awake, restart a program that closed
- **Office helpers:** check totals in an `.xlsx` file, date calculator, number to Korean money wording, unit converter

The program contains no code that connects to the network.

## Safety notes for auto-click

- A new auto-click rule starts in test mode: it only outlines where it would click.
- It refuses windows that look like payment, login, password, consent, delete or install prompts, and it waits while you are using the mouse or keyboard.
- The check is based on words, so it cannot promise to recognise every dangerous window. Watch it the first time. Ctrl+Alt+F10 (default) stops it.
- Use it only where the rules of the site or your workplace allow automation.

## Requirements

- Windows 10 or later with .NET Framework 4.x (OCR uses Windows built-in OCR; developed on Windows 11, other versions are not verified)

## Build and run

```bat
git clone https://github.com/bbangmioppa/cheokcheok.git
cd cheokcheok
build.bat
CheokCheok.exe
```

Settings are saved in a `data_share\` folder next to the executable.

To uninstall: if you turned on "start with Windows", turn it off first, then quit from the tray icon and delete the folder.

A longer user guide in Korean is in [docs/USER_GUIDE.ko.txt](docs/USER_GUIDE.ko.txt).

## Usage examples

1. **Answer the same question again and again.** Select a sentence, save it as a snippet, then pick it with a hotkey wherever you are typing.
2. **Show a colleague where to click.** Capture a region, add boxes and numbers in the editor, and paste the result into a chat or document.
3. **Enter a list into a form.** Record the steps once as a macro, link an `.xlsx` or CSV file, and write `{column name}` where each row's value should go. The source file is only read.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) and [GOOD_FIRST_ISSUES.md](GOOD_FIRST_ISSUES.md).

## License

MIT. See [LICENSE](LICENSE).

---

## 한국어 요약

반복되는 사무 작업을 줄여 주는 Windows 트레이 도구예요. 문장 넣기, 화면 캡처·녹화, 매크로, 조건 자동 누르기, 합계 검산 같은 기능이 한 프로그램에 있어요. `build.bat`으로 만들고, 설치와 관리자 권한이 필요 없어요. 인터넷에 연결하는 코드는 없어요.

- 자동 누르기는 처음엔 시험 모드이고, 결제·로그인·삭제처럼 위험해 보이는 창은 누르지 않아요. 낱말로 판단하므로 완벽하지 않아요.
- 자동화를 허용하는 곳에서만 쓰세요.
- 설정은 실행 파일 옆 `data_share\` 폴더에 저장돼요.
