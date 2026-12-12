# MEVR_Final-Project

主要部分:
1. VR
2. Arduino搖桿
3. 樹梅派
4. YOLO模型

## 做了什麼

兩個人一起玩。一個人用搖桿開飛機，一個人站在鏡頭前當小鳥。**飛機要躲，小鳥要追。** 小鳥撞到飛機，就贏了這一局。

- **VR**：飛機玩家可以戴 Quest 看飛行畫面，也可以直接看電腦。
- **自製遙控器**：用兩支搖桿控制飛機。按下黃色按鈕可以確認或重來。按下藍色按鈕可以切換飛機玩家視角。
- **YOLO 小鳥**：鏡頭認得你的動作。你歪身、張手、拍手臂，小鳥就跟著飛。
- **樹莓派雷達**：有接上雷達時，樹莓派會收到飛機在小鳥哪一邊、離多遠、高多少。

## 先準備好

1. 把 **Arduino 搖桿**用 USB 插到 Windows 電腦。接線或上傳程式請看 [Arduino 說明](<Aircraft-Physics-master - VR room/Arduino/README.md>)。
2. 把 **攝影機**接好，讓鏡頭看得到你的頭、雙肩和雙手。
3. 用 **Unity 6000.0.80f1** 打開 `Aircraft-Physics-master - VR room` 資料夾，再打開 [Farm Field - Fixed Wing](<Aircraft-Physics-master - VR room/Assets/Farm Field/Farm Field - Fixed Wing.unity>) 場景。
4. 如果是這台電腦第一次玩，先安裝 Python，再用 PowerShell 執行 `python -m pip install ultralytics opencv-python numpy`。

## 開始玩

1. **按 ▶ Play。** Unity 會自動開啟鏡頭辨識。在左上角看到骨架，就知道它有看到你。
2. **小鳥玩家張開手。** 面向鏡頭站直，雙手向左右平舉，等左上角出現 **Calibrated**（校準好了）。
3. **兩個人都按下準備好的按鈕。** 飛機玩家按一下左搖桿頂端，像按按鈕一樣，再放開。小鳥玩家用滑鼠按 **Confirm bird player**。
4. **放開左搖桿，讓它回到中間。** 等開場面板消失，就可以玩了。
5. **飛機往前跑，小鳥追上去。** 飛機玩家把左搖桿往上推加油。飛機開始在跑道上跑，再輕輕往後拉右搖桿，讓機頭抬起。小鳥玩家看電腦畫面，用身體操控小鳥。

沒有 Quest 也能玩。按 **F2** 在小鳥畫面和飛機操作員畫面之間切換。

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

小鳥平飛是 **20 m/s**，全力衝刺是 **32 m/s**。想重新校準，就按 **Calibrate (arms out)**，再把雙手張開。

### 怎麼再玩一次

看到 **Bird wins!**，或飛機自己撞到地面，先等飛機停穩。看到重來提示後，飛機玩家按一下左搖桿（D2）。如果回到開場畫面，兩個人再各按一次確認。

## 想戴 Quest 玩

1. 讓 Quest 和電腦連上同一個區域網路。
2. 在 Unity 場景裡選 **Bird Strike LAN → NetworkConnection**。把 **Host IP** 填成電腦目前的 IPv4 位址，連接埠維持 **7777**，再儲存場景。
3. 在 Unity 上方選 **Bird Strike → Build Farm Quest APK**。把產生的 `Builds/FarmQuest.apk` 裝到 Quest。
4. 先在電腦按 **Play**，再打開 Quest 裡的 **Fixed Wing Farm**。電腦右上角顯示 **Quest: Connected** 就連上了。

Quest 裡按右手把的 **B**，或按下 Arduino 的右搖桿（D3），可以在地面視角和機頭視角之間切換。

## 想用樹莓派雷達

1. 在樹莓派上啟動接收程式 `rpi_ips_radar.py`。這個專案未附樹莓派端的程式。
2. 在 Unity 農田場景選 **BirdRoot → Bird Radar Sender**，把 **Rpi IP** 填成你的樹莓派位址，**Rpi Port** 填 **5006**。
3. 按 **Play**，Unity 就會把雷達資料送到樹莓派。

如果樹莓派已設定免密碼 SSH，接收程式也放在 `rpi-class` 帳號的 `~/rpi_ws/rpi-proj/`，可以勾 **Auto Start Receiver** 讓 Windows Unity 編輯器自動啟動它。預設接收位址留白，自動啟動關閉。

## 卡住了怎麼辦

| 我看到什麼 | 我先試什麼 |
| --- | --- |
| **Pilot** 一直沒顯示 **ready** | 確認 Arduino 插好了。關閉 Arduino IDE 的 Serial Monitor，並檢查 **FlightInputManager → ArduinoFlightInput → Com Port**。場景預設是 **COM8**。 |
| 兩個人都 **ready**，畫面卻還沒開始 | 放開左搖桿上的按鈕，讓搖桿回中。 |
| 開場面板消失，飛機還在跑道 | 把左搖桿往上推，讓飛機加油。 |
| 小鳥停住，左上角沒有骨架 | 回到鏡頭前，讓它看到雙肩。若顯示 **NO DATA**，確認 Python 已裝好，並關閉其他占用鏡頭的程式。 |
| Quest 顯示 **Disconnected** | 檢查是否在同一個區域網路，確認 APK 使用的是電腦目前的 IPv4 位址。也可先按 **F2** 在電腦看飛機。 |
