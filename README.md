# WT HUD

**한국어** | [English](#english)

War Thunder 화면 위에 투명한 그래픽 HUD를 띄워 주는 Windows 프로그램입니다.
속도·연료·적기 방향·귀환 가능 여부를 게임 화면에서 바로 볼 수 있습니다. 화면 글자는 한국어와 영어를 지원합니다.

![비행 중 HUD](flight1.jpg)

> 비행 사진은 2026-12-13 버전입니다. 왼쪽 위 글자 목록, 오른쪽 위 원형 지도, TWS 레이더 화면은 게임과 다른 프로그램(WTRTI)의 화면이고 이 HUD가 그린 것이 아닙니다.

## 설치와 실행

1. Releases에서 `WT_HUD.zip`을 내려받아 아무 폴더에 풉니다.
2. 게임을 **전체 화면 창** 모드로 둡니다.
3. `WT_HUD.exe`를 실행합니다. 처음 켜면 설정 창이 열리고, 비행을 시작하면 HUD가 나옵니다.

설치 과정은 없습니다. 설정은 같은 폴더의 `WT_HUD.ini`에 저장됩니다.
자세한 사용법은 `사용법.txt`에 있습니다.

| 키 | 하는 일 |
|---|---|
| F8 | 편집 모드: 항목을 끌어서 옮기고 크기를 바꿈 |
| F9 | 내 채팅을 영어로 번역해 복사 |
| Alt + 마우스 휠 | 번역 채팅 위에서 지난 채팅 보기 |

## 기능

### 비행 정보

- 속도·고도·G·받음각·마하·연료 등을 글자나 눈금으로 표시. 항목마다 켜고 끄고, 기준값을 넘으면 빨갛게 깜빡이게 할 수 있음
- 상승각 그래프, 플랩·에어브레이크·받음각 제한 상태
- 블랙아웃 게이지: 기절한 순간을 기록해 기체마다 자동으로 맞춤
- 과속 경고: 기체별 파괴 속도(`기체별_최대속도.csv`)에 가까워지면 조준점 아래에 표시

### 귀환 게이지

초록 칸은 **지금 속도와 연료 소모로 갈 수 있는 거리**, 흰 눈금은 **가장 가까운 아군 비행장까지 거리**입니다.
둘 다 0~100 km 눈금이라 초록이 흰 눈금을 넘으면 돌아갈 수 있습니다.

![귀환 게이지](home-gauge.png)

### 적기 방향 링

![적기 방향 링](flight2.jpg)

- 미니맵에 발견된 적기의 방향과 거리. 가까울수록 노랑 → 주황 → 빨강
  (처음에는 꺼져 있음: 설정 > 적기 링·레이더 > "미니맵 적기 표시"를 켜세요)
- 10 km 안이면 깜빡이고, 5 km 안이면 더 크게 표시. AI 적기는 파란색이고 깜빡이지 않음
- 아군 기지(파란 활주로), 적 기지(보라 활주로), 폭격 지점(빨간 폭탄). 아군이 나보다 가까운 폭격 지점은 검은 폭탄 + X
- 비행장 위치를 하늘에 표시(AR)

### 지상전

- 탱크를 탔을 때, 미니맵에서 사라진 적을 마지막 자리에 연하게 남김 (기본 30초)
- 파괴된 적은 남기지 않음

### 채팅 번역

- 외국어 채팅을 한글로 번역해 게임 채팅창 위에 표시 (처음에는 꺼져 있음)
- F9: 한글로 쓰고 Enter를 누르면 영어로 번역해 복사. 게임 채팅에서 Ctrl+V로 붙여 넣음

## 설정 창

| 표시 항목 | 적기 링·레이더 |
|---|---|
| ![표시 항목](settings-items.png) | ![적기 링·레이더](settings-ring.png) |
| **지상전** | **기타** |
| ![지상전](settings-ground.png) | ![기타](settings-etc.png) |

편집 모드(F8)에서는 항목을 마우스로 끌어 옮깁니다.

![편집 모드](edit-mode.jpg)

## 어떻게 동작하나

- 게임이 내 컴퓨터 안에서만 열어 두는 주소(`http://127.0.0.1:8111`)를 읽습니다.
- 그 주소에 없는 정보(레이더 화면, 과속 경고 글자, 미니맵 위치)는 모니터 화면을 읽어서 알아냅니다.
- 게임 파일과 메모리는 건드리지 않고, 게임에 키나 마우스 입력을 보내지 않습니다.
- 인터넷은 **채팅 번역을 쓸 때만** 씁니다. 번역할 글이 구글 번역(`translate.googleapis.com`)으로 전송되고, 보낸 사람 이름은 보내지 않습니다.

자세한 내용은 `분석용_설명.txt`에 있습니다. 오버레이 프로그램이 게임 규정에 맞는지는 게임 회사 규정을 직접 확인하세요.

## 백신과 Windows 경고

서명되지 않은 프로그램이라 처음 실행할 때 "PC 보호" 창이 뜰 수 있습니다. 소스가 모두 공개되어 있으니, 걱정되면 아래 방법으로 직접 빌드해서 쓰세요.

2026-12-24에 만든 `WT_HUD.zip`을 VirusTotal에서 검사한 결과, 백신 67개 중 1개가 위험으로 표시했습니다.

- 표시한 곳: Malwarebytes, 진단 이름 `MachineLearning/Anomalous.93%`
- 알려진 바이러스 이름이 아니라, 기계 학습이 "낯선 파일"로 추정했다는 뜻의 진단입니다. 오진으로 보고 있지만, 판단은 소스와 아래 결과를 보고 직접 하세요.
- 검사한 파일의 SHA-256: `4fcdb0942b481ea008593495ca5f75f26c1c9efc2d92a606be46649e2d8fdf5f`

![2026-12-24 WT_HUD.zip의 VirusTotal 결과](virustotal.png)

## 직접 빌드

Windows에 들어 있는 C# 컴파일러(.NET Framework 4)만 있으면 됩니다.
`build.bat`을 더블클릭하면 같은 폴더에 `WT_HUD.exe`가 만들어집니다.

## 선택: WTRTI 비행 자료

`%USERPROFILE%\Downloads\WTRTI_한글판\FM` 폴더에 WTRTI의 `fm_names_db.csv`, `fm_data_db.csv`가 있으면 아래 기능에 씁니다. 없어도 프로그램은 돌아갑니다.

- 기체에 전투 플랩이 있는지 자동으로 판정
- `기체별_최대속도.csv`에 없는 기체의 파괴 속도 추정

## 파일

| 파일 | 내용 |
|---|---|
| `WT_HUD.cs` | 프로그램 전체 소스 |
| `AssemblyInfo.cs` | 실행 파일 정보 |
| `WT_HUD.manifest`, `WT_HUD.ico` | 실행 파일 설정과 아이콘 |
| `build.bat` | 빌드 |
| `기체별_최대속도.csv` | 기체별 파괴 속도 표 |
| `사용법.txt` | 사용법 |
| `분석용_설명.txt` | 프로그램이 하는 일과 하지 않는 일 (검토용) |

## 최근 바뀐 것 (2026-12-24)

- 지상전 탭 추가: 미니맵에서 사라진 적 남기기
- 채팅 자동 번역, 내 채팅 영어로 복사(F9)
- 영어 화면 추가
- 귀환 게이지를 갈 수 있는 거리로 표시
- 적기 링: 10 km 깜빡임, 5 km 강조, AI 적기 파란색
- F-35 플랩 단계와 과속 경고 속도 수정

---

# English

[한국어](#wt-hud) | **English**

WT HUD is a Windows program that draws a transparent graphic HUD on top of War Thunder.
It shows speed, fuel, enemy directions and whether you can make it back to base, right on the game screen. The interface is available in Korean and English.

![HUD in flight](flight1.jpg)

> The flight pictures show the 2026-12-13 version, in Korean. The text list at the top left, the round map at the top right and the TWS radar screen belong to the game and another program (WTRTI). They are not drawn by this HUD.

## Install and run

1. Download `WT_HUD.zip` from Releases and unzip it into any folder.
2. Set the game to **borderless / fullscreen window** mode.
3. Run `WT_HUD.exe`. The settings window opens the first time, and the HUD appears once you are flying.

**Switching to English:** the program starts in Korean. In the settings window, click the last item in the left menu (**기타**), then choose **English** in the first box (**언어 / Language**). The HUD restarts by itself in English.

There is no installer. Settings are saved in `WT_HUD.ini` in the same folder. The included manual, `사용법.txt`, is in Korean only.

| Key | What it does |
|---|---|
| F8 | Edit mode: drag items to move or resize them |
| F9 | Translate your own chat message into English and copy it |
| Alt + mouse wheel | Scroll back through the translated chat |

## Features

### Flight data

- Speed, altitude, G, angle of attack, Mach, fuel and more, as text or as scales. Each item can be turned on or off, and can blink red when it crosses a limit you set
- Climb angle scale, and the state of flaps, airbrake and AoA limiter
- Blackout gauge: adjusts itself to each aircraft from the moments you black out
- Overspeed warning: appears below the crosshair as you get close to the speed at which the aircraft breaks (`기체별_최대속도.csv`)

### Return gauge

The green bar is **how far you can fly at your current speed and fuel use**. The white mark is **the distance to the nearest friendly airfield**.
Both use the same 0 to 100 km scale, so if the green passes the white mark, you can make it back.

![Return gauge](home-gauge.png)

*Left: you can make it back. Middle: little to spare. Right: not enough fuel (blinks).*

### Enemy ring

![Enemy ring](flight2.jpg)

- Direction and distance of enemies spotted on the minimap. The color goes from yellow to orange to red as they get closer
  (off at first: turn on Settings > Enemy ring · radar > "Show minimap enemies")
- Enemies blink within 10 km and are drawn larger within 5 km. AI enemies are blue and do not blink
- Friendly bases (blue runway), enemy bases (purple runway) and bombing targets (red bomb). A bombing target that a teammate is closer to becomes a black bomb with an X
- Airfield positions marked in the sky (AR)

### Ground battles

- While you are in a tank, enemies that vanish from the minimap leave a faint mark at their last position (30 seconds by default)
- Destroyed enemies are not kept

### Chat translation

- Translates foreign chat **into Korean** and shows it over the game chat window (off at first). Other target languages are not available
- F9: type a message, press Enter, and the English translation is copied. Paste it into the game chat with Ctrl+V

## Settings window

The pictures show the Korean interface.

| Items | Enemy ring · radar |
|---|---|
| ![Items](settings-items.png) | ![Enemy ring and radar](settings-ring.png) |
| **Ground battle** | **Other** |
| ![Ground battle](settings-ground.png) | ![Other](settings-etc.png) |

In edit mode (F8), drag items with the mouse to move them.

![Edit mode](edit-mode.jpg)

## How it works

- It reads the address the game opens only on your own computer (`http://127.0.0.1:8111`).
- Information that is not available there (radar screen, overspeed text, minimap position) is read from the pixels on your monitor.
- It does not touch game files or memory, and it does not send key or mouse input to the game.
- It uses the internet **only for chat translation**. The text to translate is sent to Google Translate (`translate.googleapis.com`). The sender's name is not sent.

`분석용_설명.txt` has more detail, in Korean. Please check the game's own rules on whether overlay programs are allowed.

## Antivirus and Windows warnings

The program is not signed, so Windows may show a "Windows protected your PC" message the first time. All of the source code is here, so if you are worried, you can build it yourself as described below.

VirusTotal result for the `WT_HUD.zip` made on 2026-12-24: 1 of 67 antivirus engines flagged it.

- Flagged by Malwarebytes as `MachineLearning/Anomalous.93%`
- This is not the name of a known virus. It means that machine learning judged the file to be unusual. We believe it is a false positive, but please look at the source and the result below and decide for yourself.
- SHA-256 of the scanned file: `4fcdb0942b481ea008593495ca5f75f26c1c9efc2d92a606be46649e2d8fdf5f`

![VirusTotal result for the 2026-12-24 WT_HUD.zip](virustotal.png)

## Build it yourself

You only need the C# compiler that comes with Windows (.NET Framework 4).
Double-click `build.bat` and `WT_HUD.exe` is created in the same folder.

## Optional: WTRTI flight data

If `fm_names_db.csv` and `fm_data_db.csv` from WTRTI are in `%USERPROFILE%\Downloads\WTRTI_한글판\FM`, they are used for the following. The program also works without them.

- Detecting whether an aircraft has combat flaps
- Estimating the break speed of aircraft that are not in `기체별_최대속도.csv`

## Files

| File | Contents |
|---|---|
| `WT_HUD.cs` | The complete source code |
| `AssemblyInfo.cs` | Program information |
| `WT_HUD.manifest`, `WT_HUD.ico` | Program settings and icon |
| `build.bat` | Build script |
| `기체별_최대속도.csv` | Break speed of each aircraft |
| `사용법.txt` | Manual (Korean) |
| `분석용_설명.txt` | What the program does and does not do, for reviewers (Korean) |

## Recent changes (2026-12-24)

- Added the Ground battle tab: marks for enemies that vanish from the minimap
- Added automatic chat translation, and copying your own chat in English (F9)
- Added the English interface
- The return gauge now shows how far you can fly
- Enemy ring: blinking within 10 km, larger within 5 km, AI enemies in blue
- Corrected the F-35 flap steps and overspeed warning speed
