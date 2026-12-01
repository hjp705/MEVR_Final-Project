# Bird Strike Arduino 雙搖桿控制

此韌體與 Unity 通訊程式為本次全新建立，不依賴其他測試專案。
Arduino 只接 Windows USB；Quest 沿用現有 LAN Client 與本機 VR 渲染。
沒有修改飛行升力、阻力、推力大小、控制面靈敏度、鳥控制或網路封包。

## 接線（Arduino UNO、兩個 HW-504）

| HW-504 | 左搖桿 | 右搖桿 |
|---|---|---|
| VCC | 5V | 5V |
| GND | GND | GND |
| VRx | A0 | A2 |
| VRy | A1 | A3 |
| SW | D2 | D3 |

兩組共用 5V / GND。開關使用 INPUT_PULLUP，按下時傳送 1，未按傳送 0。
請先斷開 USB 電源接線，確認 VCC / GND 無接反再上電。

## 韌體上傳

1. 用 Arduino IDE 開啟 Arduino/BirdStrikeFlightController/BirdStrikeFlightController.ino。
2. 選 Arduino Uno 與實際 COM Port（Unity 場景預設 COM8，實際以電腦辨識為準）。
3. Unity 先停止 Play；關閉其他會占用 COM Port 的程式。
4. 按 Upload。程式會以 115200 baud、每 20 ms 輸出一筆。
5. 若用 Serial Monitor 查看，設 115200 baud；查看完必須關閉 Serial Monitor 才能回 Unity 連線。
本次只有編譯，沒有自動上傳到板子。

## 通訊格式

RC:LX,LY,RX,RY,LSW,RSW
例如：
RC:512,512,512,512,0,0

每筆以換行結束，四軸為 0～1023，兩按鍵為 0 / 1。
不輸出其他 debug 文字。Unity 能接收分段資料、CRLF、多筆連續封包；超長／格式錯誤／超範圍資料被丟棄。
無效資料不會重設有效封包計時。

## Unity Inspector 與操作

場景：Assets/Aircraft Physics/Example/Scenes/Cessna 172.unity
GameObject：FlightInputManager
Component：ArduinoFlightInput
原控制器：Aircraft > AirplaneController

已設定：
- COM8 / 115200 baud
- 每軸 Center Value=512、Dead Zone=0.1、Invert=false
- Data Timeout=0.3 秒
- Throttle Rate=0.25（滿推約 4 秒從 0% 到 100%）
- Arduino 模式為此場景預設；原本初始油門仍為 0
- FlightInputManager 和 AirplaneController 已雙向綁定
- Debug UI 可用 Show Debug UI 關閉；預設只有左下方小按鈕，點開查看

在 Aircraft 的 AirplaneController > Input Mode 切換 Keyboard / Arduino，
或在 Game 視窗點「RC input / Keyboard / Calibration」展開後切換。
Keyboard 模式會釋放此 Reader 的 COM Port，不會與 Arduino 軸同時控制。
Arduino 模式不讀取空白鍵、F、B；搖桿按鍵暫時只顯示狀態，不觸發功能。
切換模式不會把油門重設。

模式 2：
- 左 X：Yaw
- 左 Y：ThrottleInput（油門變化量）
- 右 X：Roll
- 右 Y：Pitch

四軸各有獨立 Invert。模組朝向與安裝會影響 ADC 增減方向，第一次先少量推動：
若前推減油門、前推抬頭、左右傾斜或偏航相反，反轉對應軸。
這一版保留原控制面的正負方向，尚未以你的實體搖桿確認四個軸的安裝極性。

油門邏輯：
throttle = Clamp01(throttle + ThrottleInput * throttleRate * deltaTime)
放開搖桿後變化量為 0，保留當前油門；不以搖桿 Y 直接覆蓋絕對油門。
超過 0.3 秒沒有有效資料，Pitch、Roll、Yaw、ThrottleInput 歸零，但油門設定保持。
斷線後背景每 2 秒重試，不阻塞飛行主執行緒。
UNO 開啟 Serial 時通常會重設，請等候有效 RC 資料再操作。

## 校正

1. 進入 Arduino 模式，看到 Serial Connected。
2. 放開兩個搖桿，讓四軸自然置中。
3. Debug UI 按「Calibrate centered sticks」，或 Component 選單執行 Calibrate centers。
4. 記錄四個中心，存於本機 PlayerPrefs；停止 Play 後仍保留。
5. 若要手動調 Center Value，既有 PlayerPrefs 會在下次開始時覆寫：
   重新用校正按鈕記錄，或從 Unity 的 PlayerPrefs 清除這四個 BirdStrike.RC.* 專用鍵。
校正只修正中心，不自動判斷軸方向；Invert 與 Dead Zone 仍由 Inspector 控制。
Play 模式的 Invert / COM / Dead Zone 修改若要永久保留，停止後重新設定並儲存場景。
變更 COM Port 後，先切到 Keyboard，再切回 Arduino，讓 Reader 使用新設定。

## 常見問題

- Port 被占用：關閉 Arduino Serial Monitor / Serial Plotter、其他 Unity 執行個體與 Serial 工具。
- 預設 COM8 不存在：改為裝置管理員中 Arduino 的實際連接埠。
- Connected 後仍不動：確認 Aircraft 的 Input Mode=Arduino，沒有誤選 Keyboard，四軸原始值會變。
- 自動微動：先校正，再適度增大對應 Dead Zone。
- 斷線油門仍維持：這是本次要求的保持策略；方向控制與油門變化量已歸零。
- Unity 顯示 Ports namespace 不存在：本次 API Compatibility Level 設為 .NET Framework；
  若手動改回 .NET Standard，請在 Player Other Settings 改回 .NET Framework。
  沒有安裝第三方 Serial 套件、沒有更改 Unity / Package 版本。
- Quest：不會開啟 COM Port，Android 條件編譯排除全部 System.IO.Ports / Serial thread 程式。
- Quest 飛機不同步：先檢查既有 LAN Host / Client 連線；本次沒有重建 NetworkManager。
- 停止 Play：Reader 發出停止訊號，有限讀取逾時後在 finally / using 釋放 Port；
  不會留下主動讀取迴圈，重開 Play 可以重新連線。
- 關閉 Reader 途中立刻切換模式：等待舊 Reader 結束後才建立下一個，避免重複占用。
- 既有場景有未儲存修改：外部重新載入前先另存備份，不要用舊場景覆寫本次綁定。

## 檔案與驗證

新增：
- Arduino/BirdStrikeFlightController/BirdStrikeFlightController.ino
- Assets/Scripts/Input/ArduinoFlightInput.cs
- Assets/Scripts/Input/FlightRcProtocol.cs
- Arduino/Tests/FlightRcProtocolTests.cs（獨立測試來源，不放進 Unity Assets）
修改：
- Assets/Aircraft Physics/Example/Scripts/AirplaneController.cs
- Assets/Aircraft Physics/Example/Scenes/Cessna 172.unity
- ProjectSettings/ProjectSettings.asset（API Compatibility）

已測：
- 1054 個 parser / 分段 framing / 類比值正規化 / Dead Zone / Invert / 逾時 / 油門增減、保持與上下限斷言通過。
- Windows Player 的 .NET Framework 分支編譯通過。
- Windows Editor 分支編譯通過。
- Android（沒有 SerialPort 參考）的程式分支編譯通過。
- UNO 韌體編譯通過：Flash 2398 bytes，RAM 196 bytes。
- Unity 6000.0.80f1 實際專案副本匯入、程式編譯、場景綁定檢查通過，正常以 exit code 0 結束。
- 確認場景只有一個 FlightInputManager、COM8/115200、Arduino 模式、控制器雙向引用與 API profile 正確。
- 場景原有其他 Component 區塊全部保留，鳥相機、鳥玩家及 NetworkConnection 仍存在。

尚待實體驗證：
- Arduino 上傳、COM8 實際開啟、四軸與兩按鍵實際讀值。
- 四軸模組方向是否符合前推／後拉；可能需 Invert。
- 手放中心後漂移、USB 拔插、實際停止 Play 釋放 Port。
- 實際飛行手感、你目前開啟的 Editor 重新載入後的 Play 測試、Quest APK 建置與硬體同步回歸。
程式層編譯檢查不等於已在頭盔與硬體上完整測試。

Unity API compatibility 參考：
https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/overview-of-dot-net-in-unity/dotnet-profile-support
