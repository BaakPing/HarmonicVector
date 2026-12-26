# HarmonicVector 檔案關係圖

這份圖只列目前的原始碼、場景與專案設定；`.godot/` 快取、`bin/`、`obj/` 與 Godot 自動產生的 `*.uid` 不列入。

## 一、目錄樹

```text
HarmonicVector/
├── project.godot                 主場景 = App/PlatformShell.tscn
├── HarmonicVector.csproj         Godot 4.8 .NET 專案；全部 .cs 一起編譯
├── HarmonicVector.csproj.old     舊備份，不參與編譯
├── icon.svg / icon.svg.import
├── .gitignore
├── ARCHITECTURE.md               本圖
│
├── App/                          新：平台外殼與選單，不負責音樂計算
│   ├── PlatformShell.tscn        進入遊戲的主場景
│   ├── PlatformShell.cs          主頁 → 三部曲主選單 → 選歌／過去演奏；另列獨立 3D 工具入口
│   ├── UiKit.cs                  Pro Studio Dark 共用樣式：StyleBoxFlat、按鈕、輸入框、選單、Tween 回饋
│   └── MenuBackdrop.cs           午夜碳黑漸層、淡網格、青藍光環背景
│
├── Core/                         純 C# 樂理與資料；不引用 Godot 型別
│   ├── MusicTheoryCore.cs
│   │   ├── TheoryVector3／EraDepth／InstrumentRole
│   │   ├── NoteEvent／HeldNote／Track／Measure／Score
│   │   ├── MetronomeClock／ScoreDocument
│   │   ├── MusicTheoryCore（量化、音名、舊 MapNote／MapScore）
│   │   └── HarmonicCoordinateCalculator／HarmonicCoordinate／HarmonicXAxisMode
│   ├── KeySignature.cs           新：調號、音高拼寫、自動估算
│   │   └── SpelledPitch
│   └── SongCatalog.cs            SongDefinition（含創作者／樂器標籤）、八首演奏預設資料
│
├── Era_Past/                     目前可玩的時代
│   ├── IElectricInstrument.cs    樂器統一介面＋ElectricInstrument 基底
│   ├── ElectricPiano.cs          melody 樂器
│   ├── ElectricJazzDrums.cs      rhythm 樂器
│   ├── MidiInputReceiver.cs      實體 MIDI／電腦鍵盤 → HeldNote 事件
│   ├── MetronomeClickPlayer.cs   新：把拍點合成為可關閉的滴答聲
│   ├── PastMeasureOverlay.cs     五線譜、長按時值、時值方框、調號顯示
│   ├── PastStage.cs              演奏接線、工具列、暫停、歌曲計時
│   └── PastStage.tscn            PastStage → StaffView ＋ MidiInput
│
├── Era_Present/
│   └── IEraPresentModule.cs      預留介面；暫無實作
│
├── Era_Future/                    只屬三部曲的未來玩法模組（不是 3D Plot 工具）
│   ├── IEraFutureModule.cs       預留投影介面
│   └── FutureTheoryProjector.cs  舊投影器：仍讀 MapScore 的舊座標定義
│
└── Tools/HarmonicPlot3D/          平台附加工具：三維樂理運算空間（3D Plot Graph）
    ├── HarmonicPlot3D.tscn        獨立附加工具場景（Namespace：HarmonicVector.Tools）
    └── HarmonicPlot3D.cs          3D 點線、手動／MIDI 輸入、單位、音域與攝影機
```

## 二、檔案依賴關係

箭頭 `A → B` 表示 A 使用、呼叫或實例化 B。

```mermaid
flowchart TD
    project["project.godot<br/>主場景"]
    shellScene["App/PlatformShell.tscn"]
    shell["App/PlatformShell.cs"]
    kit["App/UiKit.cs"]
    backdrop["App/MenuBackdrop.cs"]
    stageScene["Era_Past/PastStage.tscn"]
    stage["Era_Past/PastStage.cs"]
    overlay["Era_Past/PastMeasureOverlay.cs"]
    click["Era_Past/MetronomeClickPlayer.cs"]
    midi["Era_Past/MidiInputReceiver.cs"]
    instrument["Era_Past/IElectricInstrument.cs"]
    piano["Era_Past/ElectricPiano.cs"]
    drums["Era_Past/ElectricJazzDrums.cs"]
    core["Core/MusicTheoryCore.cs"]
    keys["Core/KeySignature.cs"]
    songs["Core/SongCatalog.cs"]
    present["Era_Present/IEraPresentModule.cs"]
    future["Era_Future/FutureTheoryProjector.cs"]
    futureApi["Era_Future/IEraFutureModule.cs"]
    plotScene["Tools/HarmonicPlot3D/HarmonicPlot3D.tscn"]
    plot["Tools/HarmonicPlot3D/HarmonicPlot3D.cs"]

    project -->|main_scene| shellScene
    shellScene --> shell
    shell --> kit
    shell --> backdrop
    shell --> songs
    shell --> keys
    shell -->|選歌後實例化| stageScene
    stageScene --> stage
    stage --> kit
    stage --> songs
    stage --> midi
    stage --> overlay
    stage -->|暫停未來的歌曲音頻| songAudio["SongAudio：AudioStreamPlayer<br/>目前沒有音源"]
    overlay --> midi
    overlay --> click
    overlay --> core
    overlay --> keys
    midi --> instrument
    midi --> core
    piano --> instrument
    drums --> instrument
    instrument --> core
    piano --> core
    drums --> core
    shell -.->|選單顯示鍵名| keys
    future --> futureApi
    future -->|舊 MapScore| core
    futureApi -->|TheoryVector3| core
    shell -->|獨立附加工具入口| plotScene
    plotScene --> plot
    plot --> kit
    plot --> core
    plot --> midi

    subgraph pure["Core：純 C# 資料與計算"]
        core
        keys
        songs
    end
```

## 三、主要資料流

```text
實體 MIDI／電腦鍵盤
  → MidiInputReceiver 發出 HeldNote 事件
  → PastMeasureOverlay.ScoreDocument 寫入 NoteEvent
  → 每個小節封存成 Measure／Track
  → 目前以舊 MapNote 顯示 HUD 座標

PlatformShell 選歌（SongDefinition）
  → PastStage.Configure
  → MetronomeClock：歌曲時間、拍點、暫停／繼續
         ├─ 拍點 → MetronomeClickPlayer（可選滴答聲）
         └─ 小節邊界 → ScoreDocument.SealUntil → 五線譜覆蓋層

KeySignature（手動循環或 EstimateMajor 自動估算）
  → SpelledPitch：決定音的升降拼寫與五線譜位置
  → PastMeasureOverlay 的音名、調號摘要、升降記號
```

## 四、幾個重要邊界

- `App` 只做頁面與輸入控制；音樂時間、音高、調號都在 `Core`。
- `Core` 依然沒有 `using Godot;`。它和 Godot 畫面可以分開思考，但目前仍和整個專案編譯在同一個組件。
- `MetronomeClock` 決定「何時是一拍」；`MetronomeClickPlayer` 才負責「要不要發出聲音」。因此可以關閉滴答聲而保留歌曲計時。
- 暫停時 `PastMeasureOverlay` 不再把時間餵給時鐘；`PastStage` 同時設定 `SongAudio.StreamPaused`。歌曲音頻目前是空插槽，等未來把音源放進去。
- `Era_Present` 仍只有介面；`Era_Future` 仍只是舊的座標投影器，尚未實作未來節奏軌道，也沒有把舊 `MapNote` 改成半音／五度模型。
- `Tools/HarmonicPlot3D` 是與三部曲並列的平台附加工具，不屬於 `Era_Future`。它使用 `HarmonicCoordinateCalculator` 的半音／五度座標，不影響舊 `MapNote` 與過去演奏。
- `Era_Future` 要留給未來的 3D 音樂節奏軌道；不要把樂理工具再放回去。
- 過去選歌畫面由 `PlatformShell.ShowSongSelect()` 的 `ScrollContainer → MarginContainer → VBoxContainer` 構成垂直清單；`SongCard` 是含內容子樹的 `Button`，選取時由 `Tween` 平移 `position:x`，`_Input` 處理 Up／Down 的循環選取並同步 `ScrollVertical`。
- `HarmonicVector.csproj.old` 只是舊備份；真正參與編譯的是 `HarmonicVector.csproj`。

## 五、最小操作表

| 在哪裡 | 操作 | 結果 |
|---|---|---|
| 主頁 | 開始遊戲 | 進入三部曲主選單 |
| 主頁 | 3D 樂理工具 | 直接進入獨立附加工具 |
| 三部曲主選單 | 進入過去 | 進入選歌清單 |
| 三部曲主選單 | 開啟 3D Plot | 進入獨立附加工具，不屬於未來玩法 |
| 選歌清單 | 開始演奏 | 以該歌曲的速度、拍數、調號建立新工作階段 |
| 演奏畫面工具列 | 暫停／Esc | 時間、節拍器、未來歌曲音頻一起停住；再按繼續 |
| 演奏畫面工具列 | 節拍聲／M | 開啟或關閉滴答聲，不影響歌曲時間 |
| 演奏畫面工具列 | 調號 | 手動切換下一個大調；音名、升降記號與五線譜位置一起更新 |
| 演奏畫面工具列 | 自動匹配 | 依已彈的音符估計調號；再按一下改回手動 |
| 暫停選單 | 回到主頁／重新選歌／退出遊戲 | 發出事件，由 PlatformShell 切換頁面或結束程式 |
