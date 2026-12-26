# HarmonicVector

> 以樂理運算模型為核心的跨維度音樂平台。  
> A cross-dimensional music platform built around a music-theory computation core.

## 中文

### 核心理念

HarmonicVector 把音高、音程、調性與和聲張力視為可計算的座標和關係，而不是只綁在某一種譜面或某一個樂器上。平台以純 C# 樂理核心 `Core/` 為共同基礎，讓同一組音樂資料可以投射成 2D 五線譜上的時間切片，也可以展開成 3D 空間中的幾何點、連線與和聲結構。

### 目前已完成的核心模組

#### 《位於過去的現在與未來》— `Era_Past`

- **2D 靜態五線譜**：以固定譜面觀看當下演奏，而不是傳統向左捲動的瀑布流。
- **定點循環覆蓋（Ring Buffer）**：音符寫入固定數量的格子；小節走完後覆蓋下一小節，畫面保持穩定。
- **複音細長時值光標**：同時顯示多個按住的音，保留每個音的發聲位置、持續長度與釋放時刻。
- **三態連音弧線（Tie Arc）**：以進入、延續、離開三種連音狀態呈現跨小節的銜接關係，並可切換顯示模式。
- **電鋼琴聲源**：內建最多 16 聲部的合成鋼琴，以及可開關的節拍器點擊音效；不需外部音源檔即可試聽。

#### 《三維樂理空間計算機》— `Tools/HarmonicPlot3D`

- **X 軸多模式**：線性頻率差（Hz）、平均半音位置，以及大調（2-2-1-2-2-2-1）／自然小調（2-1-2-2-1-2-2）音階模式；可切換音名／Hz 顯示，支援升降記號與主音選擇。
- **Y 軸（±半音）與 Z 軸（±純五度）**：把音高、半音差與五度圈位置同時畫成三維座標，附軸向刻度與低透明度參考網格。
- **360° 雙層 Pivot 環繞視角**：`CameraPivot → PitchPivot → Camera3D`，支援自由 360° Orbit、Pan、Zoom，以及 XY／XZ／YZ 正交視圖與水平翻轉、精確 CW／CCW 旋轉。
- **手動多點連線**：從點清單勾選任意多點後建立獨立連線群組，可閉合成多邊形、分批保存多組幾何圖形，也能只清除被勾選的連線。
- **即時樂理分析**：選取 2 個以上點即時計算音程名稱／半音數／頻率比／3D 距離、和弦名稱、最吻合的前兩個大／小調歸屬，以及 0–100% 的和聲張力指標。
- **其他工作站功能**：Undo／Redo 歷史、電鋼琴即時 Ghost 預覽、點與連線隱藏、自訂點顏色、選取高亮、預設關閉的點標籤、可折疊緊湊 UI、可調整大小的左下 Dock 與自動保存版面設定。

### 操作快捷鍵與輸入

#### 通用／電鋼琴

- **實體電鋼琴 MIDI**：開啟工具前先連接 MIDI 裝置即可；Note On／Off 會同步驅動畫面，按住期間發聲，放開後結束。
- **即時預覽模式**：按住琴鍵會出現半透明 Ghost Preview 點；放開即消失，不寫入永久點清單。按住 2 個以上 Ghost 時，樂理計算機會直接分析它們。
- **正式打點模式（關閉即時預覽）**：每次按鍵會建立永久點；新點自動勾選並高亮，方便直接「連接所選點」或分析。
- **主選單歌曲列表**：`↑`／`↓` 或滾輪選擇，`Enter`／雙擊／`PLAY` 進入。

#### 《位於過去的現在與未來》

| 按鍵 | 功能 |
|---|---|
| `A W S E D F O G Y H U J K` | 電腦鍵盤模擬電鋼琴（旋律） |
| `Z`／`X` | 降低／提高鍵盤模擬八度 |
| `Enter` | 覆蓋下一小節 |
| `I` | 切換歌曲模式／自由即興模式 |
| `T` | 切換連音弧線顯示模式 |
| `1`–`4` | 設定五線譜可見小節數 |
| `M` | 開／關節拍器音效 |
| `Esc` | 暫停／繼續演奏 |

#### 《三維樂理空間計算機》

| 操作 | 功能 |
|---|---|
| 左鍵在 3D 空白處拖曳／右鍵拖曳 | 360° Orbit 旋轉 |
| 中鍵拖曳／`Shift` + 左鍵或右鍵拖曳 | Pan 平移 |
| 滑鼠滾輪 | 透視或正交 Zoom |
| `H` | 顯示／隱藏整個 UI（plot 內 `H` 保留給 UI，不作電腦琴鍵） |
| `Ctrl+Z`／`Ctrl+Y` | Undo／Redo |
| `Delete` | 批次刪除勾選的點 |
| `A W S E D F O G Y U J K` | 電腦鍵盤模擬電鋼琴打點（實體 MIDI 同樣適用） |

> 手動輸入框／SpinBox 正在打字時，`Ctrl+Z`、`Ctrl+Y`、`Delete` 不會攔截文字編輯。
> 其餘工具列按鈕（全八度、移調、即時預覽、點標籤、參考網格、顏色等）可直接以滑鼠操作。

### 使用 Godot 4 (.NET) 開啟運行

1. 安裝 **Godot 4.8 .NET／C# 版本** 與 **.NET 10 SDK**（專案目前以 `Godot.NET.Sdk/4.8.0`、`net10.0` 建置）。
2. 以 Godot .NET 編輯器匯入本目錄的 `project.godot`；首次開啟等待 C# 專案還原／編譯完成。也可在終端機先執行：
   ```powershell
   dotnet build .\HarmonicVector.csproj
   ```
3. 主場景為 `App/PlatformShell.tscn`；按 **F5** 從平台主頁開始，再選取想用的模組。
4. 也可直接開啟 `Tools/HarmonicPlot3D/HarmonicPlot3D.tscn` 按 **F6** 單獨啟動 3D 樂理空間計算機。

---

## English

### Concept

HarmonicVector treats pitch, intervals, tonality and harmonic tension as computable coordinates and relationships. A shared pure-C# theory core (`Core/`) lets the same musical data project onto a 2D staff timeline or unfold into geometry in three-dimensional space.

### Completed Core Modules

#### *The Present and Future of the Past* — `Era_Past`

- **2D static staff**: a fixed staff view instead of a scrolling waterfall.
- **Fixed-slot ring-buffer overwrite**: notes occupy a fixed number of slots; completed measures are overwritten while the view stays still.
- **Polyphonic duration cursors**: multiple held notes are shown at once with their onset positions, durations and release points.
- **Three-state tie arcs**: incoming, continuing and outgoing tie states visualize cross-measure connections.
- **Built-in electric-piano synthesis**: up to 16 piano voices plus toggleable metronome click audio.

#### *3D Music Theory Calculator* — `Tools/HarmonicPlot3D`

- **X-axis modes**: linear frequency difference (Hz), mean semitone position, and Major / natural Minor scale spaces. Labels can switch between note names and Hz, with tonic and sharp/flat spelling controls.
- **Y-axis (± semitones) and Z-axis (± pure fifths)**: simultaneous pitch height, chromatic distance and circle-of-fifths position, with axis ticks and translucent reference grids.
- **360° two-level pivot camera**: `CameraPivot → PitchPivot → Camera3D`; orbit, pan and zoom, 2D XY/XZ/YZ views, 180° flip and precise clockwise/counter-clockwise steps.
- **Manual multi-point connections**: check any set of points to create independent connection groups, close polygons, keep several groups, and clear only selected groups.
- **Live theory analysis**: select at least two points to compute interval name, semitones, frequency ratio and 3D distance; chord name; the two best-fitting major/minor keys; and a 0–100% harmonic tension score.
- **Workstation extras**: undo/redo history, electric-piano live ghost preview, point/line visibility, custom point colors, selection highlighting, optional point labels, collapsible compact UI, a resizable bottom-left dock and persisted layout settings.

### Controls and Input

#### General / MIDI keyboard

- **Physical MIDI keyboard**: connect the device before starting; Note On/Off messages drive pitches and key-release behavior.
- **Live Preview**: held keys appear as translucent temporary Ghost Points and disappear on release without entering the permanent list. With two or more Ghost Points held, the theory calculator analyzes them directly.
- **Normal recording mode (Preview off)**: each played note becomes a permanent point. New points are automatically checked and highlighted, ready for “Connect Selected” or analysis.
- **Song lobby**: `↑` / `↓` or mouse wheel selects a track; `Enter`, double-click or `PLAY` starts it.

#### Era_Past controls

| Key | Action |
|---|---|
| `A W S E D F O G Y H U J K` | Computer-keyboard piano |
| `Z` / `X` | Lower / raise keyboard octave |
| `Enter` | Overwrite the next measure |
| `I` | Toggle song / free-improvisation mode |
| `T` | Toggle tie display mode |
| `1`–`4` | Set the number of visible measures |
| `M` | Toggle metronome audio |
| `Esc` | Pause / resume |

#### HarmonicPlot3D controls

| Input | Action |
|---|---|
| Left-drag on blank 3D space / right-drag | Orbit |
| Middle-drag / `Shift` + left- or right-drag | Pan |
| Mouse wheel | Perspective or orthographic zoom |
| `H` | Show / hide all UI (`H` is reserved here, not a piano key) |
| `Ctrl+Z` / `Ctrl+Y` | Undo / redo |
| `Delete` | Delete checked points |
| `A W S E D F O G Y U J K` | Computer-keyboard piano input (physical MIDI works the same) |

> While a text field or SpinBox is focused, `Ctrl+Z`, `Ctrl+Y` and `Delete` are left to text editing.
> Remaining toolbar toggles (all octaves, transpose, live preview, point labels, reference grid, color, etc.) are mouse-operated.

### Run with Godot 4 (.NET)

1. Install **Godot 4.8 .NET/C#** and the **.NET 10 SDK** (the project currently targets `Godot.NET.Sdk/4.8.0` and `net10.0`).
2. Import `project.godot` with the Godot .NET editor and wait for the C# project to build. From a terminal you can also run:
   ```powershell
   dotnet build .\HarmonicVector.csproj
   ```
3. The main scene is `App/PlatformShell.tscn`; press **F5** to launch the platform and choose a module.
4. To launch the calculator directly, open `Tools/HarmonicPlot3D/HarmonicPlot3D.tscn` and press **F6**.
