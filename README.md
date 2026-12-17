# MEVR_Final-Project

主要部分
1. VR
2. Arduino搖桿
3. 樹梅派
4. YOLO模型

## 做了什麼

兩個人一起玩。一個人用搖桿開飛機，一個人站在鏡頭前當小鳥。**飛機要躲，小鳥要追。** 小鳥在三分鐘內撞到飛機就贏；飛機撐到時間到就贏。

- **VR**：飛機玩家可以戴 Quest 看飛行畫面，也可以直接看電腦。
- **自製遙控器**：用兩支搖桿控制飛機。按下黃色按鈕可以確認或重來。按下藍色按鈕可以切換飛機玩家視角。
- **YOLO 小鳥**：鏡頭認得你的動作。你歪身、張手、拍手臂，小鳥就跟著飛。
- **樹莓派雷達**：有接上雷達時，樹莓派會收到飛機在小鳥哪一邊、離多遠、高多少。

## 遊戲實機展示

看看玩家如何用身體操控小鳥，以及小鳥在農田上空的飛行畫面（約 2 分 8 秒）。

https://github.com/user-attachments/assets/57409329-a1ae-45d6-a6ff-26520e2d043f



## 先準備好

1. 把 **Arduino 搖桿**用 USB 插到 Windows 電腦。接線或上傳程式請看 [Arduino 說明](<Aircraft-Physics-master - VR room/Arduino/README.md>)。
2. 把 **攝影機**接好，讓鏡頭看得到你的頭、雙肩和雙手。
3. 用 **Unity 6000.0.80f1** 打開 `Aircraft-Physics-master - VR room` 資料夾，再打開 [Farm Field - Fixed Wing](<Aircraft-Physics-master - VR room/Assets/Farm Field/Farm Field - Fixed Wing.unity>) 場景。
4. 如果是這台電腦第一次玩，先安裝 Python，再用 PowerShell 執行 `python -m pip install ultralytics opencv-python numpy`。

## 開始玩

1. **在 Unity 按 Play。** 等 **BIRD STRIKE** 主選單出現，點 **MULTIPLAYER**。
2. **小鳥玩家張開手。** 面向鏡頭站直，雙臂向左右平舉。左上角的 **POSE PREVIEW** 會顯示骨架，開場面板看到 **Calibrated** 就準備好了。
3. **兩個人都準備好。** 飛機玩家按一下**黃色按鈕（D2）**再放開。小鳥玩家用滑鼠點 **CONFIRM BIRD PLAYER**。
4. **放手，讓左搖桿回到中間。** 開場面板消失、倒數開始，就可以玩了。
5. **飛機加油，小鳥去追。** 往上推左搖桿讓飛機往前跑，再輕輕往後拉右搖桿抬起機頭。小鳥玩家照下方的動作表飛。

沒有 Quest 也能玩。電腦按 **F2** 切換小鳥和飛機畫面，切到飛機後按 **F3** 在地面視角與機頭視角之間切換。

只想測試時，在準備畫面點 **MAINTENANCE · Start now**，就能跳過雙方確認和左搖桿回中。飛機仍透過 Arduino 操控。**SINGLE PLAYER** 與 **TRAINING** 目前是預告選單。

### 我是飛機

| 我怎麼動 | 飛機怎麼動 |
| --- | --- |
| 左搖桿往上推／往下拉 | 加油／減油 |
| 左搖桿往左／往右 | 機頭往左／往右轉 |
| 右搖桿往左／往右 | 機身往左／往右傾 |
| 右搖桿往上／往下 | 機頭往下／往上 |
| 按一下左邊黃色按鈕 | 確認或重來 |
| 按一下右邊藍色按鈕 | 切換視角 |

### 我是小鳥

| 我怎麼動 | 小鳥怎麼飛 |
| --- | --- |
| 身體往左／往右歪 | 往左／往右轉 |
| 身體往前傾／往後仰 | 往下俯衝／往上拉升 |
| 手臂用力往下拍 | 往上飛一點 |
| 雙手張開 | 滑翔，慢一點往下掉 |
| 彎著手肘，用前臂畫圈 | 加速追飛機 |

小鳥平飛是 **20 m/s**，全力衝刺是 **32 m/s**。想重新校準，就在小鳥畫面按 **CALIBRATE · Arms out**，再把雙臂平舉。畫面顯示 **TRACKING LOST** 時，小鳥會停下，回到鏡頭前就能繼續飛。

## 誰贏了？怎麼再玩一次？

- **BIRD WINS!**：小鳥在時間內撞到飛機。等飛機停穩，電腦就能按 **PLAY AGAIN**，也可以按黃色按鈕（D2）。
- **PILOT WINS!**：倒數到 **00:00** 時飛機還沒被撞到。按 **PLAY AGAIN** 或黃色按鈕（D2）回到準備畫面。
- **飛機自己墜機**：畫面會顯示墜機，並倒數五秒。比賽時間暫停；五秒後飛機自動回到跑道，恢復搖桿控制，從剩下的時間繼續。

上方顯示剩餘時間。**最後 10 秒會變紅並跳動**。勝利後，電腦會顯示這一局的命中／生存時間、最高速和飛行距離。

## 設定與特效

在主選單點 **SETTINGS**，或在遊戲中按 **Esc** 開啟本機選單再進入設定。選單開著時，雙人比賽會繼續。

| 我想要什麼 | 在哪裡開 |
| --- | --- |
| 調整音量 | **SETTINGS → MASTER VOLUME** |
| 看 Arduino、YOLO 和網路資料 | 電腦按 **F4**，或切換 **DEBUG MODE** |
| 減少畫面上的跳動 | **SETTINGS → REDUCED MOTION** |
| 飛得越快，畫面邊緣越有速度感 | **FLIGHT EFFECTS → SPEED LINES** |
| 拍翅時飄出幾片羽毛 | **FLIGHT EFFECTS → FEATHERS** |
| 看飛機有多遠，以及它飛去哪邊 | **FLIGHT EFFECTS → TARGET FRAME** |

三種飛行特效預設關閉，可在電腦的小鳥畫面個別開啟。開啟 **REDUCED MOTION** 時，速度線和羽毛會暫停，目標框仍可顯示。

## 想戴 Quest 玩

1. 讓 Quest 和電腦連上同一個區域網路。
2. 在 Unity 場景裡選 **Bird Strike LAN → NetworkConnection**。把 **Host IP** 填成電腦目前的 IPv4 位址，連接埠維持 **7777**，再儲存場景。
3. 在 Unity 上方選 **Bird Strike → Build Farm Quest APK**。把產生的 `Builds/FarmQuest.apk` 裝到 Quest。
4. 先在電腦按 **Play**，再打開 Quest 裡的 **Fixed Wing Farm**。電腦的多人準備畫面顯示 **QUEST CONNECTED** 就連上了。

Quest 裡按右手把的 **B** 或藍色按鈕（D3）可以切換地面／機頭視角。右手 **A** 開關除錯資料，左手 **X** 開關減少動態效果。更新專案後需重建並安裝 APK，Quest 才會顯示新版介面。

## 想用樹莓派雷達

1. 在樹莓派上啟動接收程式 `rpi_ips_radar.py`。這個專案未附樹莓派端的程式。
2. 先停止 Play。在農田場景選 **BirdRoot → Bird Radar Sender**，填入樹莓派的 **Rpi IP**，確認 **Rpi Port** 和接收程式一致（預設 **5006**），再按 **Ctrl+S** 儲存。
3. 按 **Play**，Unity 就會把雷達資料送到樹莓派。

如果樹莓派已設定免密碼 SSH，接收程式也放在 `rpi-class` 帳號的 `~/rpi_ws/rpi-proj/`，可以勾 **Auto Start Receiver** 讓 Windows Unity 編輯器自動啟動它。預設接收位址留白，自動啟動關閉。

## 卡住了怎麼辦

| 我看到什麼 | 我先試什麼 |
| --- | --- |
| **Pilot** 一直沒顯示 **ready** | 確認 Arduino 插好了。關閉 Arduino IDE 的 Serial Monitor，並檢查 **FlightInputManager → ArduinoFlightInput → Com Port**。場景預設是 **COM8**。 |
| 兩個人都 **ready**，畫面卻還沒開始 | 放開黃色按鈕（D2），讓左搖桿回中。 |
| 開場面板消失，飛機還在跑道 | 把左搖桿往上推，讓飛機加油。 |
| 小鳥停住，左上角沒有骨架 | 回到鏡頭前，讓它看到雙肩。若還是沒骨架，按 **F4** 看 YOLO 狀態。確認 Python 已裝好，並關閉其他占用鏡頭的程式。 |
| Quest 顯示 **Disconnected** | 檢查是否在同一個區域網路，確認 APK 使用的是電腦目前的 IPv4 位址。也可先按 **F2** 在電腦看飛機。 |
