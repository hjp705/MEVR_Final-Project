# 無人機模擬器｜農田版

這是一個雙人遊戲。**飛機玩家**用接在 Windows 電腦上的 Arduino 雙搖桿駕駛固定翼無人機，戴 Quest 看飛行畫面。**小鳥玩家**在同一台電腦用鍵盤飛行，從小鳥的跟拍畫面嘗試撞擊無人機。Windows 負責計算飛行物理和判定回合結果，Quest 透過區網同步畫面。

## 快速開始

1. 用 **Unity 6000.0.80f1** 開啟專案，選擇 [Farm Field - Fixed Wing](<Assets/Farm Field/Farm Field - Fixed Wing.unity>)。農田版與海上場景各自獨立。
2. 用 USB 把 Arduino 接到 Windows。場景預設 **COM8、115200 baud**。如果實際 COM 埠不同，在 `FlightInputManager → ArduinoFlightInput → Com Port` 改成正確值。按 Play 前先關閉 Arduino IDE 的 Serial Monitor。
3. 在 Quest 安裝農田版 **Fixed Wing Farm**。目前發行檔為 `FixedWingFarm-Woodland.apk`，或在 Unity 使用 **Bird Strike → Build Farm Quest APK**，預設輸出到 `Builds/FarmQuest.apk`。
4. 確認 Quest 和電腦在同一個區網。農田場景目前的主機位址是 **192.168.0.85**，連接埠是 **UDP 7777**。如果電腦的 Wi-Fi IPv4 改了，在場景的 `Bird Strike LAN → NetworkConnection → Host IP` 更新位址、儲存場景並重建 Quest APK。
5. 電腦按 **Play**，再開啟 Quest App。電腦的小鳥畫面右上角會顯示 **Quest: Connected** 或 **Quest: Disconnected**；**Network settings** 可查看主機狀態。

## 遊戲流程

1. **雙方確認**。飛機玩家按 Arduino **D2** 或左搖桿按壓，小鳥玩家在電腦點 **Confirm bird player**。雙方就緒後，放開按鈕、讓左搖桿回中，飛機和小鳥才會開始活動。
2. **起飛與追逐**。無人機從草地跑道起飛，小鳥從電腦的跟拍畫面操控。飛機玩家可以在地面操作員視角和機頭 FPV 之間切換。
3. **小鳥撞中無人機**。回合結束。電腦顯示 **Bird wins!** 並噴出彩帶，Quest 顯示紅色驚嘆號與 **Aircraft Defeat**。飛機會失去推力和操控，繼續由物理模擬下落。等飛機停穩後按 **D2**，兩個角色回到起始位置並重新確認，開始下一回合。
4. **飛機自行墜機或撞山**。飛機失去推力後繼續下落或滑行。接地停穩才顯示復位提示。按 **D2** 回到跑道，放開按鈕並讓油門回中，即可再次起飛。

## 操作方式

| 玩家 | 操作 | 功能 |
| --- | --- | --- |
| 飛機 | Arduino 左搖桿左右 | 偏航 |
| 飛機 | Arduino 左搖桿上下 | 增減油門。回中時維持目前油門，滿推約 2 秒可從 0% 加到 100% |
| 飛機 | Arduino 右搖桿左右 | 翻滾 |
| 飛機 | Arduino 右搖桿上下 | 俯仰 |
| 飛機 | **D2**／左搖桿按壓 | 確認、復位或開啟下一回合 |
| 飛機 | **D3**／右搖桿按壓 | 切換 Quest 的地面操作員視角與機頭 FPV。Quest 右手 **B** 也可切換視角 |
| 小鳥 | **J / L** | 左轉／右轉 |
| 小鳥 | **I / K** | 爬升／下降 |

操作小鳥前，先點一下 Unity 的 **Game** 視窗。放開方向鍵後，小鳥維持航向向前飛。在電腦可用 **F2** 切換小鳥／操作員畫面，進入操作員畫面後可用 **F3** 切換地面與 FPV。電腦預設顯示小鳥跟拍。

## Arduino 接線與測試

使用 Arduino UNO 和兩個 HW-504。兩組共用 **5V** 與 **GND**，詳細步驟見 [Arduino 接線與韌體說明](Arduino/README.md)。

| 腳位 | 左搖桿 | 右搖桿 |
| --- | --- | --- |
| VRx | A0 | A2 |
| VRy | A1 | A3 |
| SW | D2 | D3 |

現有[雙搖桿韌體](Arduino/BirdStrikeFlightController/BirdStrikeFlightController.ino)已回報兩顆按鍵。若要加獨立常開按鈕，把它並聯在對應的 **D2 或 D3 與 GND** 之間。按下時才接地，放開時由 Arduino 內部上拉。

若按鍵沒反應，先停止 Unity Play Mode，用 Serial Monitor 以 **115200 baud** 觀察 `RC:LX,LY,RX,RY,LSW,RSW`。按左／右搖桿時，第 5／6 個數字應從 `0` 變成 `1`，放開回到 `0`。回 Unity 後也可看開場畫面的 D2／D3 即時狀態，或在左下角展開 **RC input / Keyboard / Calibration** 檢查軸值。

## 目前進度

- **場景**：已有草地起降區、地面站位、風動草、環繞山脊、雲、樹林與溪流。
- **飛行**：沿用 Unity 固定翼氣動架構，農田版採低速調校。小鳥遇山會轉離，無人機撞山會失去推力並在停穩後進入復位流程。
- **遊戲流程**：已完成雙人確認、撞擊判定、勝負畫面、彩帶與回合重開。
- **驗證**：已用 Unity Play Mode 驗證開場確認、小鳥操控、近失與撞擊、墜落復位及山體碰撞。已建置農田版 Quest APK；完整的 Arduino＋Windows＋Quest 實機聯測尚待完成。
- **下一步**：接入組員的 Python 小鳥控制程式。已預留 `FarmBirdSteering.SetExternalSteering(Vector2)`，接收 `[-1, 1]` 的轉向與升降兩軸，正值代表右轉與爬升。Unity 端應在主執行緒呼叫。外部輸入逾時後會回到鍵盤控制，通訊格式等待組員程式確認。

---

# Aircraft-Physics
Fixed wing aircraft physics for Unity. Based on paper by Khan and Nahon 2015.

**W. Khan and M. Nahon**, "Real-time modeling of agile fixed-wing UAV aerodynamics," 2015 *International Conference on Unmanned Aircraft Systems* (ICUAS), Denver, CO, 2015, pp. 1188-1195, doi: 10.1109/ICUAS.2015.7152411.

 [__Video__](https://youtu.be/p3jDJ9FtTyM) explaining the basics of how the system works.

![Thumbnail](./Images/Thumbnail.png "Video thumbnail") 

## Getting started

To get started download the repo and open the project in Unity. Open the scene *Cessna-172* in the folder *Assets/Aircraft Physics/Example/Scenes*. In this scene I set up a simple plane. You can try to fly it by hitting play and using instructions on the screen. 

*Note that this is not a fully realistic Cessna-172. The equations in Khan and Nahon 2015 result in about a 1.5 times more drag than measured for real Cessna. This is probably the result of me using the model outside of its range of applicability. Because of this reason I had to multiply the thrust of the real plane by 1.5. The other significant difference is in the position of the center of mass. Unity doesn't allow to set density to individual colliders, so the COM is way off.*

## Components
Let's see what components do we have on the *Aircraft* game object. First of all, there is a `Rigidbody`. Note that it has it's Drag and Angular Drag fields set to zero. Unity's built-in drag will mess up the physics of the plane. Though you *can* have a little bit of angular drag for extra stability, you don't *need* it.

The second component is `AircraftPhysics`. It applies aerodynamic forces and thrust to the `Rigidbody`. It exposes a field for the thrust force in newtons and a list of `AeroSurface`s. This model computes the total force and torque acting on an airplane as a sum of impacts of separate parts, represented by the game objects with `AeroSurface` components. `AeroSurface` can be a wing, or a part of a wing, or a part of a tail etc. The rectangular gizmos represent all the `AeroSurface`s that constitute this aircraft. The child object of *Aircraft* called *Aerodynamics* contains as its children a number of `AeroSurface`s referenced in the list in `AircraftPhysics`. 

![Gizmos](./Images/aerosurfaces_gizmos.png) 

The last component is `AircraftController`. It interacts with the `AircraftPhysics` and `AeroSurface`s to apply control inputs to the plane. `AircraftPhysics` and `AeroSurface` are the core parts of the system and don't need to be changed most of the time. The `AircraftController` however is written as an example which you can expand upon.

The another important child of *Aircraft* called *Collision* has all the colliders which constitute the plane. For gears I use Unity's `WheelCollider`. It can be tricky to work with and quite unpredictable (though the same can probably be said about this system). You can change `WheelCollider` for something simpler and more robust. 

## AeroSurface

Let's take a look at the `AeroSurface`'s inspector. 

![AeroSurface inspector](./Images/aerosurface_inspector.png) 

It has a reference to a `AeroSurfaceConfig`. It is a `ScriptableObject` that contains the aerodynamic parameters of the surface. 
| Parameter        | Description | 
| :------------- |:-------------|
| Lift Slope     | Slope angle of the lift coefficient in low angle of attack mode |
| Skin Friction  | Determines how much drag the surface creates due to friction (note, that drag is also created due to lift) |
| Zero Lift AoA | Angle of attack at which surface creates zero lift |
| Stall Angle High/Low | Angles of attack at which stall starts |
| Chord | Mean [chord](https://en.wikipedia.org/wiki/Chord_(aeronautics)) of the surface|
| Flap Fraction | How much of the surface is movable as a control surface. Shown by the gizmo as an orange region |
| Span | Length of the surface |
| Aspect Ratio | [Aspect Ratio](https://en.wikipedia.org/wiki/Aspect_ratio_(aeronautics)). Can be calculated from the chord and span automatically or set manually for the surfaces which are a part of a longer one. For example the wings are made of two parts stacked next to each other, so the flaps and ailerons could be controlled separately. In this case the aspect ratio for the parts should be set manually as an aspect ratio of the whole wing.|

Each `AeroSurface` with non zero Flap Fraction has a moving part, which deflection angle can be set by a SetFlapAngle method. Using them allows to implement [control surfaces](https://en.wikipedia.org/wiki/Flight_control_surfaces). `AirplaneController` has a list of `AeroSurface`s marked as control surfaces. It sets their deflection angles according to their input type. As an example there are Pitch, Yaw, Roll and Flap types. Input multiplier is needed for the surfaces to react to the input in opposite directions (like [ailerons](https://en.wikipedia.org/wiki/Aileron)).

## Editor tools

The important part of constructing an aircraft is to understand the balance of it. This system has some rudimentary editor tools for that. First of all, it shows positions of the center of mass (COM, orange wire sphere) and the aerodynamic center (ADC, blue wire sphere). The latter is defined as a point of application of aerodynamic forces. Secondly, it shows force of gravity and combined aerodynamic forces (arrows pointing from the centers COM and ADC spheres). Lastly, it shows lift, drag and torque acting on each surface as blue, red and green arrows. 

The scriptable object *AircraftPhysicsDisplaySettings* in the *Core/Config* folder allows to change the appearance of this gizmos. You can also choose angle of attack, airspeed and air density for which forces are calculated in Edit mode.

![Display settings](./Images/display_settings.png)





