# 척척 도우미 (CheokCheok Helper) `v1.42.2`

**엑셀 합계 검산과 긴 화면 캡처를 한 번에** 해결하는 Windows 트레이 업무 도구예요.  
설치·관리자 권한·외부 SDK·인터넷 연결 없이, 실행 파일 하나로 바로 쓸 수 있어요.

---

## 바로 시작하기 (3단계)

1. **내려받기**: [Releases](https://github.com/bbangmioppa/cheokcheok/releases/latest)에서 `cheokcheok-v1.42.2-win-x64.zip`을 받아요.
2. **압축 풀기**: 원하는 폴더에 압축을 풀어요.
3. **실행**: `CheokCheok.exe`를 두 번 눌러 켜면 오른쪽 아래 트레이에 아이콘이 떠요.

> 설정과 저장 자료는 실행 파일 옆 `data_share\` 폴더에만 보관돼요. 지울 때는 설정에서 'Windows 시작 시 자동 실행'을 먼저 끄고, 트레이에서 끝낸 뒤 폴더를 지우면 깔끔하게 사라져요.

---

## 주요 기능

### 엑셀 검산 · 업무 도우미
- **엑셀 합계 검산**: `.xlsx` 파일의 합계·소계 식과 실제 더한 값을 비교해 틀린 줄을 찾아 줘요.
- **날짜 · 금액 · 단위 계산**: 날짜 계산, 숫자를 한글 금액으로 바꾸기, 단위 변환.
- **문서 항목 추출**: 캡처한 계약서·견적서에서 정해 둔 항목을 읽어 이 PC에 모아 둬요.
- **알리미 · 집중 타이머**: 정한 시각 알림, 홈의 25분 집중 / 5분 쉬기 타이머.

### 화면 캡처 · 글자 뽑기 · 녹화
- **긴 화면(스크롤) 캡처 & 영역 캡처**: 긴 웹·문서를 한 장으로 이어 찍고, 도형·화살표·순서 번호를 넣어 바로 복사해요.
- **글자 뽑기 (`Ctrl+Alt+O`)**: 일반 프로그램 창은 원본 글자를 오타 없이 바로 읽고, 그림·영상 속 글자는 Windows 내장 OCR과 오프라인 한글 보정으로 읽어 복사해요.
- **압정 고정 · 돋보기 · 사진 합치기**: 캡처를 화면 맨 위에 고정, 단축키를 누르는 동안 2배 돋보기(`Ctrl+Alt+B`), 사진 2~3장 가로·세로 합치기.
- **화면 녹화**: 선택한 영역을 GIF · MP4 · AVI로 녹화하고 앞뒤 구간을 잘라 저장해요.

### 스마트 클립보드 · 글쓰기
- **스마트 클립보드 (`Win+V` / `Ctrl+Alt+V`)**: 글·링크·사진을 색으로 구분해 기록하고, 카드에서 [바로 붙여넣기]·[복사]·수정·검색을 바로 해요.
- **한 줄씩 붙여넣기**: 여러 줄을 복사해 둔 뒤 `Ctrl+Alt+Shift+V`를 누를 때마다 한 줄씩 차례대로 넣어요.
- **글 정리 · 문장 넣기**: 한영 오타 고치기(`dkssud` ↔ `안녕`), 선택한 산술식 계산, 서식 지우고 붙이기, 자주 쓰는 문장(빈칸 채우기 틀 포함), 빠른 메모.

### 대시보드 · 퀵 휠 · 창·화면 편의
- **새 대시보드 & `Ctrl+K` 초성 검색**: 어두운 에메랄드 기본 스킨, 6카드 홈, 단축키 모음, 최적화 모드(장식 움직임 일괄 끄기).
- **원형 퀵 휠 (`Ctrl+Alt+Z`)**: 마우스 둘레에 자주 쓰는 기능을 최대 24개(쪽 넘김)까지 띄워 한 번에 실행해요.
- **화면 위젯 · 편의 기능**: 미니 알약 바 / 화면 끝 숨김 서랍, 창 배치 저장·복원, 야간 블루라이트 필터, 마우스 흔들면 커서 2배, `Alt+휠` 창 투명도, 화면 꺼짐 방지, 꺼진 프로그램 다시 켜기.

### 매크로 · 조건 자동 누르기 (반복 자동화)
- **매크로**: 키보드·마우스 동작을 녹화해 단축키로 재생하고, `.xlsx`/CSV 표의 각 줄을 `{열 이름}`으로 채워 반복 실행해요. 예약 시작·자동 종료와 통제 분리 모드(배경 입력 우선)를 지원해요.
- **조건 자동 누르기**: 지정한 그림이나 글자가 화면에 나타날 때 자동으로 눌러 줘요.
  - 새 규칙은 처음에 **시험 모드**(누를 자리만 테두리로 표시)로 시작해요.
  - 결제·로그인·비밀번호·동의·삭제·설치처럼 위험해 보이는 창은 거절하고, 사용자가 마우스·키보드를 쓰는 중에는 기다려요.
  - 낱말 기반 판정이므로 모든 위험 창을 100% 보장하지는 않아요. 처음 실행할 때는 꼭 지켜보고, `Ctrl+Alt+F10`(기본값)으로 언제든 멈출 수 있어요. 자동화가 허용된 곳에서만 사용하세요.

---

## 화면 미리보기

> 아래 화면은 모두 가짜 예시 자료로 찍었어요. (v1.42.2에는 새 대시보드·스마트 클립보드·원형 퀵 휠 등이 추가됐어요.)

![메인 화면](docs/screenshots/home.png)

![캡처 편집](docs/screenshots/capture-editor.png)

![합계 검산 결과](docs/screenshots/sum-check.png)

![조건 자동 누르기](docs/screenshots/auto-click.png)

---

## 직접 빌드하기

Windows에 기본으로 들어 있는 .NET Framework 4 컴파일러(`csc.exe`)만 사용해요. 별도 SDK나 NuGet 패키지가 필요 없어요.

- **요구 사양**: Windows 10 이상 (.NET Framework 4.x · 글자 뽑기는 Windows 내장 OCR 사용)

```bat
git clone https://github.com/bbangmioppa/cheokcheok.git
cd cheokcheok
build.bat
CheokCheok.exe
```

자세한 바뀐 내용은 [CHANGELOG.md](CHANGELOG.md), 사용법은 [docs/USER_GUIDE.ko.txt](docs/USER_GUIDE.ko.txt), 기여 방법은 [CONTRIBUTING.md](CONTRIBUTING.md)와 [GOOD_FIRST_ISSUES.md](GOOD_FIRST_ISSUES.md)를 참고하세요.

---

## 라이선스

- 본 프로젝트는 **MIT License**로 배포돼요. 자세한 내용은 [LICENSE](LICENSE)를 보세요.
- 오프라인 한글 OCR 보정에 포함된 단어 빈도 사전(`ko_dic.gz`)은 **mecab-ko-dic** (Apache License 2.0)을 바탕으로 경량화했어요.
- 프로그램 안에는 인터넷으로 연결하는 코드가 없어요.

---

## English Summary

**CheokCheok Helper (`v1.42.2`)** is a lightweight, offline Windows tray utility for repetitive office work — starting with **Excel sum verification and long scrolling screen capture** in a single portable executable.

- **Quick start**: Download `cheokcheok-v1.42.2-win-x64.zip` from [Releases](https://github.com/bbangmioppa/cheokcheok/releases/latest), unzip, and run `CheokCheok.exe` (no installer, no admin rights, no network code).
- **Highlights**: Excel `.xlsx` sum checker, scrolling/region capture & annotation, GIF/MP4/AVI recording, hybrid UIA + offline Windows OCR text extraction, smart clipboard with direct paste & line-by-line paste, radial quick wheel, dashboard with `Ctrl+K` search, window & comfort utilities, and keyboard/mouse macros with guarded auto-click.
- **Build from source**: Run `build.bat` on Windows 10/11 (uses built-in .NET Framework 4 `csc.exe`, zero external packages).
- **UI language**: Currently Korean only. Translation PRs are welcome — see [CONTRIBUTING.md](CONTRIBUTING.md).
- **License**: MIT ([LICENSE](LICENSE)); bundled `ko_dic.gz` is derived from `mecab-ko-dic` (Apache 2.0).
