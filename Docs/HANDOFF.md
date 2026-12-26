# 작업 인계 (HANDOFF) — 현재 상태

지난 경위는 `Docs/CHANGELOG.md`에 있다. 이 문서는 현재 값만 둔다.

## 1. 테스트 후 지울 임시 항목
- 캠프 처벌 확인 장치 — 삭제 조건: 캠프 처벌이 잘 작동하는 것을 확인하면.
  - `Assets/Script/Main/CampLoiterDebug.cs` 파일 전체 (경고 영역 붉은 테두리, 상점 예외 영역 파란 테두리, 화면 왼쪽 확인용 수치)
  - `CampLoiterPenalty.Create`의 `go.AddComponent<CampLoiterDebug>();` 한 줄
  - `TestMode.cs`의 "캠프 처벌 확인창 열기/닫기" 버튼 (`CampLoiterDebug.Visible`을 쓰므로 위 파일을 지우면 같이 지워야 컴파일됨)
- 군락 생성 제외 구역 표시 — 삭제 조건: 군락 생성 위치 확인이 끝나면.
  - `TestMode.cs`의 '[임시] 군락 생성 제외 구역 표시' 토글, `ColonySystem.ShowZones`·`UpdateZones`
- 포탑 사거리 원 표시 — 삭제 조건: 포탑 사거리 확인이 끝나면.
  - `TestMode.cs`의 '포탑 사거리 원 표시 (임시)' 토글, `TurretSystem.ShowRange`, `Turret.cs`의 사거리 원 코드
- 보스 임시 연출 — 삭제 조건: Boss1_effect 시트를 칸별로 잘라 연결하면.
  - 2페이즈 발밑 붉은 빛 = 납작한 원(`SpriteFx.RageHeat`)을 `auraColor`로 칠해 보스 바로 뒤 층에 둠 (`BossEnrageFx`). 목표 그림: Boss1_effect_1 맨 아래 줄 먼지, Boss1_effect_5 두 번째 줄 붉은 고리.
- 추적 불폭발 땅 구르기 임시 연출 — 삭제 조건: 보스 땅 구르기 그림·애니가 생기면.
  - `BossFireTrailPattern.Run` 시작의 `BossFire` 애니 트리거 + `SpriteFx.BossStepDust`(크기 1.4) + `CameraShake.Play(0.05, 0.12)`.
- 중간급 패턴 임시 연출 — 삭제 조건: 포효·레이저 전용 그림이 생기면 (기획서 6장 에셋).
  - 포효 준비 자세 = `BossFire` 애니 트리거 + 외침 `Anj_DashYelling` + `CameraShake.Play(0.2, 0.4)` + `SpriteFx.BossDustBurst`, 실패 충격파 = `BossDustBurst`(플레이어 발밑) + 흔들림 (`BossRoarPattern`). 키 칸은 키 그림이 없어 `RunConfig.slotSprite` 양피지 칸 + 글자, 게이지는 기지 체력 바 그림.
  - 레이저 조준선·빔은 `LineRenderer` 단색 선(`BossLaserPattern.NewLine`). 레이저 발사 지점 `laserOriginOffset` (0,-1)은 입 위치 가값.
- 안 쓰는 임시 효과음 파일 5개(`Assets/Audio/SFX_Temp/temp_*.wav`, 연결은 모두 새 소리로 바뀜) — 삭제 조건: 사용자가 초벌 교체한 소리(상자 열림·코인 부족·밤 시작·시간 정지 시작/해제)를 듣고 확정하면 폴더째 삭제.
- 안 쓰는 코드 — 삭제 조건: 다음 밤 웨이브 작업 때 정리.
  - `NightDefense.BossScheduleText`(대장 예정 시점 텍스트)는 화면 표시가 지워져 쓰는 곳이 없는 속성으로 남아 있다.

## 2. 알려진 문제·버그 후보
- 플레이 진입 때 `Character.Speed`(`Player.OnEnable`에서 호출) 등에서 NullReferenceException이 나는 경우가 있다(2026-12-10 기록에는 Player·Spawner·Option·Weapon·AchiveManager도). 원인 미확인. 스크립트를 고친 직후 도메인 리로드 뒤 플레이를 켤 때 주로 보였다.
- `Wood_Fence.png.meta`가 git에 올라가 있지 않다. 스프라이트를 다시 자르면 ID가 바뀌어 참조가 끊길 수 있다.
- 설정 창의 게임·조작·기타 탭은 내용이 비어 있다.
- 저장소에 없는 파일(`.gitignore`): 소리 파일(wav·mp3·ogg) 전부(사용자 결정)와 외부 에셋 `Pixel Art Town Asset`·`Pixel BG Object Asset`·`Undead Survivor Asset`의 원본(재배포 금지·조건 모름). `.meta`와 우리가 만들거나 고친 파일은 올라가 있어, 다른 PC에서는 같은 폴더에 원본을 넣은 뒤 유니티를 열면 이어진다. 넣지 않으면 맵 타일·일부 그림이 비고 소리가 나지 않으며, 유니티가 짝 없는 `.meta`를 지우므로 그 삭제를 커밋하지 말 것. 소리와 그림 원본은 따로 보관해야 함(CozyUI, `SFX/Custom/Eat_Crunch`, 새 배경음은 이 PC에만 있음). Pixel Art Town의 `TopDownCharacterController.cs`는 유니티 6에 맞게 고친 파일이라 원본을 새로 받으면 다시 고쳐야 할 수 있음.

## 3. 시스템별 현재 사양

### 낮/밤 흐름
- 낮 `dayDuration` 100초 → 귀환 준비 `returnPrepTime` 15초 → 밤 `nightDuration` 80초 → 아침 선택지. 4사이클 뒤 5일 차 낮 `lastDayTime` 60초 → 보스. `GameManager.maxGameTime`은 시작 때 `RunConfig.totalTime`(780)으로 설정, 귀환 준비 동안 `gameTime` 정지. 마지막 날 = `LastDay`(계산값 5).
- 낮 엘리트 확률: `Spawner.RollElite` = `spawnData[일차].chance`(%, 1~5일 차 6/2/2/4/6, Main.unity) x `RunStat.EliteChance`. 군락 호위도 같은 규칙.
- 귀환 준비: 낮 스폰 정지(밤 동안에도 정지, 아침 재개), 상점·캠프 처벌 정지. 화면 위 경고 문구 + [MHS] Ready for night (같은 때 뜨는 의뢰 판정 알림은 귀환 준비 동안 `bannerReturnPrepY` 205로 올려 타이머와 경고 문구 사이에, 군락 실패 문구는 그 아래 `colonyWarningY` 60, 평소 알림 높이 `bannerY` 170). 알림은 아침 선택지·레벨업 창이 떠 있으면 닫힌 뒤에 나오고, 결과 화면에서는 나오지 않는다, 기지가 화면 밖이면 가장자리 표시, 기지 방향 60° 안으로 움직이면 이동속도 +50%(체력바 아래 달리기 아이콘 special_icon_7, `returnBuffIconSize` 34·`returnBuffIconGap` 4).
- 보스전에는 시간 제한이 없고(보스 처치 또는 사망까지), 보스 등장 후 낮·밤이 멈춰 일차도 오르지 않는다. 보스 등장(`GameManager.isBossSpawn`) 뒤에는 낮 일반 몬스터를 새로 소환하지 않는다(`Spawner.Update`). 보스 등장 순간(`DayNightCycle.OnBossAppeared` → `BossFieldClear.Run`) 필드의 일반 몬스터(`Enemy.FadeVanish`)·중간보스(`MiniBoss.HideForNight`, 가라앉지 않음)·경험치 구슬(`Exp.FadeOut`)·코인(`Coin.FadeAll`)·열지 않은 보상 상자(`RewardBox.FadeOut`)가 보상 없이 `RunConfig.bossClearFadeTime` 0.6초에 걸쳐 투명해지며 사라져 보스만 남는다.
- 보스 등장 때 캠프 철수(`CampWithdraw.Run`, `OnBossAppeared`에서 호출): 가운데 캠프만 대상(이름이 `campWithdrawRoots` "Camp Zone"·"Map Object"인 오브젝트 아래 + 캠프 영역(여유 `campWithdrawMargin` 1) 안 스프라이트 + 상점 NPC). 울타리(바깥)부터 `campWithdrawSpread` 1.2초에 걸쳐 차례로, 하나당 `campWithdrawFadeTime` 0.5초 동안 크기 x`campWithdrawEndScale` 0.6까지 작아지며 투명해져 꺼지고, 시작 때 먼지(`SpriteFx.BossStepDust`, 크기 0.8)·충돌체 끔. 바닥 타일·맵 외곽·나뭇잎·구름 그림자·투사체는 남음. 시작 즉시 `CampZone.Withdraw`로 출입 금지 벽을 끄고 `CampZone.Instance`를 비움(우회·FreeSpot·캠프 처벌 판정 꺼짐). 게임이 멈추면 연출도 멈춤(게임 시간 기준), 판마다 한 번. 중간보스·군락·캠프 처벌·밤 웨이브도 보스전에 멈춘다.
- 캠프 구조물 그림자(`CampShadow`, 수치는 `RunConfig` '캠프 그림자'): 게임 시작 때 캠프 구조물(철수 대상과 같은 묶음) 그림의 윤곽을 오른쪽 위로 눕혀 만듦(`campShadowSlope` 0.65, 0.22) + 바닥에 닿은 곳의 얇은 그늘. 낮 진하기 `campShadowAlpha` 0.38, 밤 x`campShadowNightMul` 0.5, 겹쳐도 더 진해지지 않음. 모닥불은 바닥 그늘만(`campShadowContactOnly`). 문은 여닫을 때 다시 만듦. 땅 바로 위 층이라 캐릭터를 가리지 않고, 철수 때 구조물과 함께 사라짐. 씬 파일에는 없음.
- 낮 스폰 표 단계 = 일차 - 1 (`Spawner.CurrentLevel`). 중간보스 능력치 기준도 같은 단계.
- 중간보스 등장: n일 차 낮 시작 + `miniBossDelayFirst`(50) / `miniBossDelay`(30). `MiniBossConfig.stageTimes`는 쓰지 않는다.
- 야간 강화 없음: `DayNightCycle.MonsterBuff`는 0 (`nightBuffRate`·`bloodNightBuffMul`은 값만 남음).
- 밤 시야 `nightVisionRadius` 0.286. 어둠 판(`DayNightCycle.PlaceVignette`)은 플레이어가 맵 구석(카메라 제한 밖)에 있어 화면 가장자리·밖에 있어도 화면 전체를 덮도록, 판 중심에서 화면 끝까지 거리의 2배 이상으로 키운다. 밤에는 화면 밖으로 나간 나뭇잎이 다시 들어오지 않고, 아침에 `mapLeafResumeSpread`(4초)에 걸쳐 다시 들어온다.

### 밤 웨이브 (NightDefense)
- 경로: Main 씬 `Wave Path`(숲 (-41.4,-8.9) → 모서리 (0,-8.9) → 입구 문 (0,1.85)), 길이 52.15칸. 길 폭 `nightLaneWidth` 안에서만 흩어지고, 꺾이는 곳 앞뒤 `cornerBlend` 1.2 동안 방향을 섞는다.
- 체력 = `nightHp[일차]`(6/60/96/120) x (1 + `RunStat.NightHpAdd`). 밤에는 엘리트 없음. 처치 시 코인 100% + 경험치 구슬 1개.
- 속도 3종(`speedTypeRate` 65/20/15%): 일반 x(1±0.1), 돌격 x0.8 → 경로 30~70% 지점에서 1.5초 x2.5 돌진, 굼벵이 x0.6. 기본 속도는 가중 평균 이동 시간이 `nightTravelTime`(25, 질주하는 밤 25/1.4 ≈ 17.9)이 되게 `BaseNightSpeed`로 계산. 걷기 애니 x`nightWalkAnimMul` 0.7.
- 스폰 단계: 잔잔 x1.6 4~6초 / 보통 x1.0 6~10초 / 러시 x0.4 3~5초, 첫 단계 보통, 같은 확률, 러시 연속 금지, 대장 직후 3초 러시 금지. 총 수 = floor(밤 길이 / 기존 간격 1.2/1.0/0.8/0.6) = 66/80/100/133, 다 내면 종료. 남은 수를 러시로만 낼 수 있으면 러시 고정, 예정보다 `phasePaceSlack` 4마리 넘게 앞서면 잔잔.
- 플레이어와 물리 충돌 없음(`Physics2D.IgnoreCollision`), 겹침으로 `Player.ContactHit`(기존 접촉 피해). 밤 동안 Rigidbody2D Kinematic + useFullKinematicContacts + Interpolate. 재배치(`RePostion`) 제외.
- 넉백: 경로를 거슬러 `넉백 거리 x nightKnockbackMul`(0.5), 시작점보다 뒤·길 밖으로는 안 감, 최소 `nightKnockbackMinTime` 0.3초.
- 입구 도달: 기지 체력 -1(`baseMaxHp` 100), `Enemy.FadeVanish`(`gateFadeTime` 0.45초) + 문 별·먼지 효과 + 문 오브젝트 흔들림 + `CameraShake`(`baseHitShakePower` 0.08, `baseHitShakeTime` 0.18), 보상 없음. 기지 체력 0이면 플레이어 사망과 같은 실패.
- 아침: 길 위 밤 몬스터 즉시 소멸(보상·기지 피해 없음).
- 감속: 냉기 발자국과 끈적이 장판은 곱하지 않고 가장 강한 하나.

### 메인 보스 패턴 (BossPattern)
- 사이클: 견제 `cycleSideCount` 2회 → 중간급 `cycleMidCountMin~Max` 1~2회 → 대형급 1회 → 숨고르기 → 처음으로. 등록 패턴이 없는 등급은 건너뜀(대형급이 없으면 숨고르기도 없음). 직전 패턴은 다시 안 고름(후보 1개면 허용). 사이클 위치는 필드라 거리 재배치(StopAttack/StartAttack) 뒤에도 이어짐. 사이클 시작은 거리 재배치 착지, 또는 땅에 있는데 사이클이 돌지 않을 때(`BossReposition.FixedUpdate`가 `BossPattern.AttackRunning`을 보고 켬, 플레이어 가까이에서 등장한 경우).
- 패턴 등록: `IBossPattern`(이름·등급 `BossPatternTier` Side/Mid/Big·`Run`). 내장 4종 = 돌 던지기·칼날 연속 쏘기(견제), 돌진·점프 착지(중간급). 컴포넌트 = 추적 불폭발(견제), 포효·화염의 벽 1·2(중간급), 광폭 연속 돌진·연속 발자국 찍기·중앙 회전 불길(대형급). 보스 프리팹에 `IBossPattern` 컴포넌트를 붙이면 자동 등록. 패턴은 `Phase`(1/2)를 읽을 수 있음.
- 몸 충돌: 보스 질량 `bossMass` 100000(플레이어 15)이라 플레이어가 몸으로 밀어도 움직이지 않음. 이동을 멈춘 동안(패턴 정지·숨고르기·재배치 대기)은 매 물리 프레임 속도를 0으로 둠. 돌진·이동은 속도·`MovePosition`이라 영향 없음. 걸어가며 미는 플레이어가 그 방향으로 벽(`Wall` 태그)에 막혀 있으면(`pinTouchGap` 0.12 안에서 닿음 + `pinWallGap` 0.2 안에 벽) 보스가 더 나아가지 않음(`PlayerPinned`). 그래도 보스전 중 플레이어가 바깥 벽 안쪽 면(`OffscreenSpawn.TryGetWallInner`)을 `wallEscapeSlack` 0.08 넘게 벗어나면 안쪽으로 되돌림(`Player.KeepInsideWalls`, `wallEscapeMax` 4보다 멀면 건드리지 않음).
- 간격 `patternInterval` 4초, 2페이즈 x`enrageIntervalMul` 0.75(=3초). 패턴 내부 예고 시간에는 배율 없음. `RunStat.BossInterval`은 곱하지 않음(쓰는 카드 없음). 기존 `interval` 필드는 사용 안 함.
- 숨고르기(대형급 뒤): 제자리 대기(이동·재배치 없음). 1페이즈 최대 `breatherMaxTime` 6초·누적 피해 `breatherBreakDamage` 200, 2페이즈 `enrageBreatherMaxTime` 4초·`enrageBreatherBreakDamage` 150(둘 다 가값). 누적은 1회 상한 적용 뒤 실제 피해(상한 무시 피해·지속 피해 포함). 피해로 풀리면 몸 털기(`shakeDuration` 0.3초, `shakeWidth` 0.12). 입김 `breathInterval` 1.7초마다 입 아래로 옅은 김 한 덩이(`SpriteFx.BossBreath`, 크기 `breathSize` 1.1, 입 위치 = 그림 가운데에서 높이 x`breathMouthDrop` 0.24 아래). 제자리에 `stillFrameDelay` 0.12초 넘게 서 있으면(숨고르기·포효·패턴 대기 모두) 걷는 그림(`stillFramePrefixes` Anjanath_move_/tired_)을 첫 장 00으로 고정해 다리가 움직이지 않음(`HoldStillFrame`, 위치 변화로 판단). 고정된 동안(패턴 자세 중에는 제외): 숨쉬기 = 셰이더에서 발과 그림 맨 위는 그대로 두고 몸통만 옆으로 `stillChestWiden` 0.02·위로 `stillBodyRise` 0.006만큼, 들이쉼 → 내쉼 → 쉼(`breathRestRate` 0.22) 순서로 `stillBreathPeriod` 3.6초 주기(숨고르기 중 x`tiredBreathScale` 1.3 빠르게, `HitFeedback.SetBreath`), 눈 깜빡임 = `blinkInterval` 2.2~4.5초마다 `blinkTime` 0.13초 동안 눈 감은 그림. 숨고르기 동안 눈 감은 그림(`Boss_Anjanath_EyesClosed`, 같은 이름 칸으로 LateUpdate에서 교체) + 머리 위 기절 표시(`BossFxArt.StunOn` → `DizzyStars`: 게임 이펙트와 같은 그림체의 반짝임 `stunStarCount` 3개가 납작한 원(`stunOrbitFlatten` 0.3)을 `stunOrbitSpeed` 200도/초로 돎, 보스는 그림 위 끝에서 높이 x`stunBossHeadDrop` 0.3 내려온 곳. 옛 노란 만화 별 그림은 쓰지 않음). 숨고르기가 공격 중단·사망으로 끊기면 LateUpdate가 눈·별을 바로 되돌림.
- 2페이즈: 체력 `enragePhaseRatio` 0.5 이하 순간 1회. 기존 처리(지침 애니, 이동속도 x`enrageMoveMul` 0.7 = 2.5 → 1.75, `BossBerserkMode`의 발사 수·돌진 수치 교체)는 그대로, 하던 패턴·숨고르기가 끝나면 패턴 간격을 기다리지 않고 `OnEnragePhase` = 광폭화 연출(`BossEnrageFx`) → 포효 확정 시전 1회(사이클 횟수에 안 넣음, 직전 패턴으로 기록).
- 광폭화 연출(`BossEnrageFx`, 보스 프리팹): ① 모으기 `gatherTime` 0.9초(머리를 낮추고 떪, 불티가 몸으로 모임, 주변 어두워짐 `dimColor`) → ② 폭발(외침, 화면 흔들림 `burstShake` 0.35, 붉은 고리 `ringSize` 11, 양옆 불기둥 `pillarCount` 3쌍) 뒤 `burstHoldTime` 0.9초 버팀 → 포효(외침 소리는 `skipYell`로 생략) → ③ 2페이즈 내내 몸이 붉게 일렁임(`glowMin` 0.22~`glowMax` 0.5, 주기 `glowPeriod` 1.6초), 불티 `emberInterval` 0.12초, 뜨거운 김 `hotBreathInterval` 2.4초, 발밑 붉은 빛(`auraScale` 8, `auraOffsetY` -2.7, `auraColor`). 숨고르기 중에는 빛 x`restRate` 0.35, 불티·김 멈춤. 쓰러지면 꺼짐. 모으기 시작부터 버팀이 끝날 때까지(약 1.8초) 보스는 피해를 받지 않고, 맞으면 머리 위에 '무적' 글자(`BossPattern.Invincible`, 사용자 지시). 이어지는 포효부터는 다시 맞음. 플레이어에게 주는 피해는 없음. 몸 빛은 `HitSprite.shader`의 `_Glow`(`HitFeedback.SetGlow`).
- 2페이즈 발자국 동시 발동: 화염의 벽 2·중앙 회전 불길·추적 불폭발을 시작할 때 `stompComboChance` 0.5 확률로 연속 발자국 찍기를 함께 실행(`BossStompPattern.StartCombo`, 사용자 지시). `stompComboDelay` 0.2초 뒤 시작하고 재배치·회전 불길 점프 중이면 착지까지 기다림. 동시 실행 발자국은 보스 정지(`holdStill`)를 건드리지 않음. 조준 레이저는 대상 아님(사용자 결정 '화염의 벽 2만').
- 2페이즈 연계: 화염의 벽 2가 끝났을 때 불길이 남아 있으면 간격 없이 견제 패턴 1회를 바로 실행(사이클 횟수에 안 넣음, 로그 '연계견제'), 그 뒤는 평소 간격.
- 점프 동작(점프 착지·거리 재배치·중앙 회전 불길 공용, `BossReposition`): 웅크림 `jumpCrouchTime` 0.4초(머리를 낮추고 `jumpCrouchDrop` 0.35 내려감, 이때는 맞음) → 솟구침 `jumpRiseTime` 0.24초(뛰는 그림, 처음부터 같은 빠르기로 튀어오름 `jumpRiseCurve` 1, 뛰어오른 자리에 그림자가 남아 `jumpShadowShrink` 0.35까지 작아짐, 이 순간부터 충돌체 꺼짐) → 화면 밖 대기 → 낙하 `landFallTime` 0.6초(떨어질수록 빨라짐) → 착지 뒤 `landHoldTime` 0.35초 웅크린 채 버팀. 시작부터 착지까지 약 3.3초(착지 예고·낙하 시간은 그대로). 그림은 늘이거나 부풀리지 않음. 옛 `fallingSpeed`는 쓰지 않음.
- 점프 착지 패턴은 거리 재배치와 같은 루틴을 공격 중단·재시작 없이 호출(`BossReposition.RunLandingPattern`). 거리 재배치(13 초과·쿨타임 20초)는 이동 수단으로 유지. 돌진·광폭 연속 돌진·중앙 회전 불길 직후에는 `afterDashGrace` 5초 동안 재배치 안 함(`BossReposition.HoldAfterDash`). 도약 중 착지 예고 = 그림자의 자식으로 붙은 붉은 범위 원(`BossLandingMark`, 가로 `landingMarkDiameter` 5 x 세로 비율 `landingMarkFlatten` 0.6, 색 `landingMarkColor`) + 바깥에서 `landingMarkPulse` 0.7초마다 조여드는 고리. 옛 고리 그림 예고(`landingWarnSize`)는 쓰지 않음. 그림자·예고 원 = 발이 닿는 자리. 몸 가운데는 그보다 `landingFeetDrop` 2.5 위에 착지(중앙 회전 불길의 고정 목표는 몸 가운데가 목표에 옴). 착지 흙·파편·불꽃은 발끝 높이에 두고 불꽃은 양발 바깥에서 솟음. 착지 돌은 발밑(0,-2.5)에서 퍼짐. 울타리 회피로 착지점을 옮기면 그림자·예고·실제 착지점을 함께 이동.
- 발밑 이펙트 위치: 전부 `BossPattern.Feet`(몸 가운데에서 `footDrop` 3.2 아래 = 발끝)·`Foot(오른발)`(가로 `footSpread` 2.1)을 씀. -2.5는 주둥이 높이라 먼지·불꽃이 얼굴을 가림(파동 고리와 칼날·돌 발사 자리만 -2.5). 땅 튀김·착지 땅 터짐·가운데 먼지는 몸 뒤에 그림(`BossDepthSort`). 보스 탄에 맞은 폭발은 탄 위치가 아니라 플레이어 몸에 둠. 보스가 맞을 때 튀는 불꽃 크기 = 보스 프리팹 `BossPattern.hitSparkScale` 2.
- 예고 공통: 직선 예고는 케스킹 돌진 화살표(`MiniBossConfig.chargeWarn*`)를 그대로 쓰는 `BossWarnLine`(돌진·광폭 돌진·레이저·3줄 불길·회전 불길 갈래). 돌진 예고는 `BossDashDelay` 동안 플레이어를 따라가는 화살표(길이 = 속도 x `dashTime` 2.3, 폭 `dashWarnWidth` 3). 돌진·광폭 연속 돌진·레이저·회전 불길 화살표는 보스 몸(가운데에서 `warnBodyHalf` 2.6 x 3.8의 둥근 네모) 바깥으로 나간 곳에서 `warnBodyGap` 0.1 띄워 시작하고 보스 아래 층에 그려 몸과 겹치지 않음(`BossWarnLine.AvoidBody`). 돌진 경로·판정은 그대로. 돌진 속도 `DashSpeed` 1페이즈 10.4·2페이즈(`BossBerserkMode`) 15.6(8·12에서 30% 상향, 사용자 지시), `dashTime`을 3에서 2.3으로 줄여 돌진 거리는 그대로. 돌 던지기·칼날은 투사체가 곧 예고라 예고 없음. 직선 불길 그림 = `FireWall_1/2`(`BossFlameLine`, 그림 크기 = 판정 폭 x`firewallSizeMul` 1.05 x`firewallThickness` 1.7 + 바닥 불빛 띠 폭 x`firewallGlowWidth` 1.6, 판정 폭은 그대로. 불길 조각은 화면 아래쪽일수록 위에 그려 줄끼리 겹쳐도 앞뒤가 맞고, 보스 발 선보다 위는 보스 뒤·아래는 앞), 보스 바닥 이펙트 앞뒤 정렬 = `BossDepthSort`(추적 불폭발 예고·불길, 발자국 고리·금·먼지·폭발): 보스 그림과 겹치는 동안만 보스 층으로 옮겨 발 선(`BossPattern.FeetY`)보다 위면 보스 뒤, 아래면 앞, 바닥에 깔린 그림은 항상 보스 아래. 원형 범위 예고 = `Range_effect_2/3`(시트의 고리가 칸 경계에 걸쳐 있어 `SpriteFx.Recut`으로 프레임마다 자기 고리만 남기고 한가운데에 맞춰 다시 자름), 돌진 예고 발밑 원 = 다 그려진 붉은 원 한 장 크기 고정(`SpriteFx.BossWarning`, 머리 위 표시 없음), 패턴 자세 = `BossFxArt.dashReadyFrames` 6장(0 머리 낮춤 → 1·2 머리를 들며 기울임 → 3 코 빛남 → 4·5 귀 세움)을 실제 애니메이션처럼 넘김: 패턴이 매 프레임 `BossPattern.ShowPose(자세)` 또는 `LoopPose(시작, 끝, 초당 장수)`를 부르면 지금 그림에서 그 자세까지 사이 그림을 `poseFps` 12로 차례로 지나간 뒤 멈춰 있고, 부르기를 멈추면 같은 속도로 서 있는 그림까지 되돌아감(돌진 출발 직전처럼 애니메이터가 아직 준비 동작이면 마지막 자세 유지). 몸을 늘이거나 부풀리거나 두 그림을 겹치는 처리는 쓰지 않음(각각 고무줄·심장·잔상처럼 보였음). 돌진·광폭 연속 돌진 = `dashPawFrom~To` 0~2를 `dashPawFps` 7로 왕복하며 땅을 긁다가 출발 `dashReadySnapTime` 0.45초 전 귀를 세움(`ShowDashReady`) + 발밑 먼지 `dashReadyDustInterval` 0.57초, 포효 = 귀를 세운 뒤 4↔5를 초당 3장으로 왕복(`roarLoopFps`), 조준 레이저 = 땅을 긁다가 조준 끝 `laserDrawTime` 0.7초에 몸을 낮추며(`laserAimPoseFrame` 2) 조준 반대쪽으로 `laserDrawBack` 0.45 당김 → 방향 고정부터 코 빛남(`laserPoseFrame` 3) → 쏘는 동안 조준 쪽으로 `laserLunge` 0.4 내밈. 몸 전체 동작(`BossPattern`): `SlamAt(초, 높이, 찍을 때 할 일)` = 웅크림 `slamCrouchTime` 0.24초 → 뜀 `slamAirTime` 0.42초(`BossFxArt.slamFrame` + 바닥에 남는 그림자 `shadowSprite`) → 지정한 순간에 땅을 찍음 → `slamHoldTime` 0.24초 버팀, `RoarWalk(초당 장수)` = 포효한 채 발을 옮김(`roarWalkFrames` 10장, 입을 여닫지 않음), `LeanTo(거리)` = 몸을 당기거나 내밂. 모두 그림만 옮김(`HitFeedback.SetOffset` → 셰이더 `_Offset`)이라 보스 위치·충돌체·판정은 그대로이고, 사망·숨고르기·돌진·재배치 점프 때 취소됨. 패턴 중 가만히 서서 눈만 깜빡이거나 입을 여닫는 반복은 사용자가 거절해 쓰지 않음, 땅 불폭발 = `Boss1_groundFire`. 그림 묶음은 보스 프리팹 `BossFxArt`(메뉴 'MonNyang/보스 이펙트 에셋 설정'으로 자르고 연결).
- 돌 던지기(사방 발사): 투사체 BigRock 애니(animCon[1]), 발사 지점 돌 파편, 소리 Anj_Rock. 발사 수·피해는 기존 그대로.
- 칼날 연속 쏘기: 발사 수 1페이즈 `bladeCountMin~Max` 8~12·간격 `bladeInterval` 0.1, 2페이즈 `enrageBladeCountMin~Max` 12~18·`enrageBladeInterval` 0.0667(옛 OBulletCount 10/15와 같은 비율, `OBulletCount`는 칼날에 안 씀). 조준은 몸 가운데가 아니라 칼날이 나가는 발밑(`BladeMuzzle` 0,-2.5)에서 잼(`BladeAim`). 방향은 시작 때 플레이어 쪽, 발사마다 `bladeTurnSpeedMax` 23도/초까지만 플레이어 쪽으로 회전. 피해·속도는 기존 그대로. 그림은 3.10x1.29인데 판정은 반경 0.7 원(지름 1.4)이라 양 끝 0.85씩은 닿아도 맞지 않음(다른 보스 탄과 같은 판정). 연출: 첫 칼날 전 준비 `bladeWindup` 0.35초(입 앞 빛 모임 + 먼지, 끝날 때 다시 조준), 발사마다 초승달 바람(`SpriteFx.BossSlash`), 날아가는 칼날 잔상(`bladeGhostInterval` 0.04초, `bladeGhostLife` 0.22초). 쏠 때 바람은 초승달 두 겹(`bladeSlashSize` 3.6·`bladeWindSize` 3.2)이 칼날 뒤를 `bladeWindSpeed` 6으로 따라가다 사라지고(`bladeWindFps` 14, 색 `bladeWindColor`), 보스와 겹치는 동안은 몸 뒤에 그림.
- 추적 불폭발(견제, `BossFireTrailPattern` 컴포넌트): 땅 구르기 `fireTrailWindup` 0.5초 → `fireTrailDuration` 3.5초 동안 `fireTrailInterval` 0.4초마다(9개) 플레이어 발밑(충돌체 아래 가운데)에 예고 → `fireTrailDelay` 0.5초 뒤 폭발. 판정은 타원(가로 반경 `fireTrailRadius` 1.0, 세로 x`fireTrailHeightRatio` 0.5), 피해 `fireTrailDamage` 8(임시), 피해 경로는 보스 투사체와 같음(회피 무적·랜스 패링 적용). 예고 = 프레임별 원 중심 피벗을 보정한 `Range_effect_2` 원형 경고, 폭발 = `Boss1_groundFire` 상승 8프레임 → 사그라듦 8프레임 → 마지막 프레임 `groundFireFadeOut` 0.45초 페이드(판정 지름 x`explosionSizeMul` 1.4). `BossFireTrailPattern.ClearAll()`로 남은 장판 전부 제거. 시작 효과음 `startSfx` Anj_FireShoot(채널이 차 있어도 빠지지 않게 `PlaySfxPriority`).
- 포효(중간급, `BossRoarPattern`, 입력 QTE): 시작 순간 필드의 보스 투사체(`BossBullet`)·불폭발 장판·레이저·불길 전부 제거(`BossPattern.ClearHazards(true)`). 보스는 제자리(`holdStill`), 다른 패턴 없음. 포효하는 동안 귀를 세운 자세(`roarPoseTime` 0.35초에 걸쳐)로 버티며 `roarWaveInterval` 0.55초마다 발밑에서 파동이 퍼짐(`SpriteFx.BossRoarWave`, 크기 `roarWaveSize` 9, 흔들림 `roarWaveShake` 0.03, 고리는 보스 몸 아래에 그림). 플레이어는 QTE 입력만 가능(`PlayerLocked`: 이동·회피·강제 이동·메인무기·R 스킬·보조무기·필살기·아이템 사용 정지, 시작 때 회피·넉백 이동 멈춤). `roarInputGrace` 0.4초 뒤 머리 위(`headGap` 1.45, 키 칸 `keySize` 84·간격 `keyGap` 12·글자 `keyFontSize` 54, 게이지 높이 `gaugeHeight` 18)에 W/A/S/D `roarCommandMin~Max` 4~5개 + `roarTimeLimit` 3초 게이지(다음 키 조금 크게, 입력한 칸 초록). 성공 = 정지 해제만(공격속도 버프 없음, 사용자 결정으로 기획서 '고양감' 삭제). 시간 초과 = 충격파 `roarDamage` 15(임시) + 보스 반대쪽 넉백(속도 15, 0.8초 이동 불가). 오입력은 기본 그 키만 무시, `roarWrongInputFails` 켜면 즉시 실패. 일시정지 중 제한시간 멈춤. 보스 사망·비활성화·다시하기 때 정지 해제. 묶인 동안 플레이어 머리 위 기절 별(크기 `stunSizePlayer` 1.8, 성공하면 끔, 실패 충격파 뒤 넉백 시간 동안 유지). `KeyDownSource`는 상태값 측정용 입력 대체(평소 null).
- 화염의 벽 1 : 조준 레이저(중간급, `BossLaserPattern`): 보스 정지(조준하는 동안 땅을 긁다가 몸을 낮추며 뒤로 당김 + 입 앞으로 빛이 모임, 방향이 고정되면 코가 빛나는 자세, 쏘는 동안 몸을 내밂, 쏠 때마다 발밑 먼지. 불덩이는 조준 자세의 입 위치 `laserMouthOffset` (-0.3, -1.6)에서 `laserShotStartScale` 0.3 크기로 나와 `laserShotGrowTime` 0.14초에 원래 크기가 되고 항상 보스 위에 그림), 화살표 예고(크기 `laserWarnWidth` 2)가 `laserAimTime` 1.5초 동안 플레이어 발밑을 따라감 → `laserLockTime` 0.3초 깜빡임과 함께 각도 고정 → 고정 방향에서 시작해 불덩이(Boss1_effect_0 1줄) `laserShotCount` 6개를 `laserShotInterval` 0.1초마다 속도 `laserShotSpeed` 25로 연사, 연사 동안 조준이 플레이어 쪽으로 초당 `laserFireTurnSpeed` 40도까지 회전(사용자 결정 '발사 중에도 회전 추적'). 불덩이 그림은 왼쪽 아래로 나는 모양이라 `laserShotArtAngle` 200도 보정(그림 크기 `laserShotSize` 2.6, 판정 폭 `laserWidth` 0.8, 길이 `laserLength` 40), 패턴당 최대 1회 `laserDamage` 15(임시). 효과음은 예고 때 중복 재생하지 않고 실제 첫 발사 시 `Anj_FireShoot`.
- 화염의 벽 2 : 3줄 순차 불길(중간급, `BossFlameRowPattern`): 보스 정지. 노리는 동안 땅을 긁고(`flamePawFps` 6), 첫 불길이 솟는 순간에 맞춰 뛰어올라 땅을 찍음(`flameSlamHeight` 1.3, 흔들림 `flameSlamShake` 0.22, 파동 `flameSlamWave` 7). 1번째 벽은 맵 가장자리 무작위 지점에서 플레이어 발밑을 지나 반대편까지, 예고가 `flameRowTrackTime` 2초 동안 플레이어를 따라 돌다가 확정. 2·3번째 벽은 플레이어 동선을 막는 직선(`flameBlockPath` 켜짐, 사용자 지시): 2번째 = 이동 방향 앞, 3번째 = 이동 방향 옆(좌우 무작위)을 막는 방향의 수직 ±`flameBlockSpread` 25도로 가로지름(맵 끝에서 끝까지). 플레이어와 벽 거리는 실행마다 `flameBlockWideChance` 0.5 확률로 넓게 `flameBlockWide` 4~6.5, 나머지는 좁게 `flameBlockNarrow` 1.5~3(사용자 결정 '좁거나 넓거나 무작위'). 이동 방향은 입력이 아니라 패턴 중 실제 위치 변화 평균(`flameBlockMoveSmooth` 0.25초), `flameBlockMoveMin` 0.8칸/초보다 느리면 서 있는 것으로 보고 무작위 방향. 앞 줄과 최소 `flameRowMinAngle` 35도 차이 나게 최대 20회 다시 선택. 끄면 화면 안 무작위 직선(`flameRowScreenMargin` 1.5). 줄마다 `flameRowInterval` 0.4초 간격으로 `flameWarnTime` 0.8초 예고 뒤 `FireWall_1` 불길이 솟아 `flameDuration` 4초 유지 후 `FireWall_2` 꺼짐 프레임으로 끝난다. 불길 그림 크기는 판정 폭의 1.05배, 조각 간격은 판정 폭과 같고 한 줄의 모든 조각이 같은 프레임으로 움직인다. 배치·판정은 기존 방식 유지. 첫 불길이 솟을 때 `Anj_FireShoot` 1회 재생. 솟을 때 `flameHitDamage` 10, 밟으면 `flameDotInterval` 0.5초마다 `flameDotDamage` 3.
- 광폭 연속 돌진(대형급, `BossRushPattern`): 보스 정지, 붉은 빛(`rushGlowColor`·`rushGlowPulse` 8). 1번째 = `rushWindup` 1.2초 동안 화살표가 플레이어를 따라가다 바로 돌진. 2번째부터 = `rushRetargetPause` 0.3초 따라간 뒤 방향 확정 → `rushLockWait` 1초 고정 화살표 → 돌진(사용자 결정, 확정 경로를 보고 피할 수 있게). 돌진은 플레이어(미끼 포함) 쪽 직선(속도 `rushSpeed` 18, 최대 `rushDistance` 12, 맵 사각형 안, 판정 폭 `rushHitWidth` 3, 1회당 최대 `rushDamage` 20 임시). 1페이즈 `rushDashCount1` 2회, 2페이즈 `rushDashCount2` 3회이고 3차는 포효 `rushEnrageRoarTime` 0.5초(따라가는 시간에 더함) 뒤 광폭(속도 x1.4, 폭 x1.5)하고 지나간 궤적에 `FireWall_1` 불길 흔적(폭 1.5, 2초, 0.5초마다 3 임시). 돌진 중 몸 충돌을 꺼 플레이어를 밀지 않음. 재배치 점프 중에는 시작하지 않고, 준비·돌진 중 점프가 시작되면 중단.
- 연속 발자국 찍기(대형급, `BossStompPattern`): 보스 정지, 시작 포효 `stompRoarTime` 0.8초 → `stompSlamEvery` 3개(0.9초)마다 입을 다문 채 뛰어올라 땅을 찍고(`stompSlamHeight` 0.9, 흔들림 `stompSlamShake` 0.16) 그때 발밑 파동(`stompWaveSize` 6). 2페이즈 동시 발동 때는 보스 몸을 움직이지 않음. 제자리에서 빠르게 발을 구르는 방식은 떼쓰는 것처럼 보여 쓰지 않음·먼지·흔들림과 함께 12~16개를 0.3초마다 생성. 위치: `stompAimRatio` 0.4는 플레이어 발밑을 노림(이동 방향으로 `stompAimLead` 0.25만큼 앞, 흩어짐 `stompAimSpread` 0.5), 나머지는 플레이어 둘레 `stompNearRange` 1.6~5 거리(화면·맵 안, 여백 `stompScreenMargin` 1.5). 예고: 다시 자른 `Range_effect_3` 고리(고리 선 = 판정 범위, `stompRingFill` 0.52) 안에서 붉은 바탕이 차오르다 `stompDelay` 0.6초에 다 차면 폭발, 고리는 `stompRingFadeTime` 0.2초 동안 사라짐 + 충격 고리. 판정은 고리와 같은 원(반경 `stompRadius` 1.2, 세로 비율 `stompHeightRatio` 1), 피해 15 임시. 폭발은 `boss1_footprint` 균열·먼지·폭발.
- 중앙 회전 불길(대형급, `BossSpinFlamePattern`): 맵 중앙(`DayNightCycle.MapCenter`)으로 재배치와 같은 점프(`BossReposition.RunJumpTo`: 그림자가 플레이어를 따라가지 않음, 착지 돌 사방 발사 없음, 약 3.3초)로 착지한 뒤 패턴 끝까지 제자리(재배치 컴포넌트가 없으면 `spinJumpTime` 1초 미끄러짐). `spinPrepTime` 1.2초 갈래마다 화살표 예고(보스는 땅을 긁다가 불길이 켜지는 순간에 땅을 찍음, `spinSlamHeight` 1.3) → 귀를 세워 포효한 채 천천히 발을 옮기며(`spinWalkFps` 6, 쏠림 `spinSway` 0.18, 발밑 파동 `spinWaveInterval` 1.6초마다) `spinArmCount` 7갈래 `FireWall_1/2` 불길이 `spinAngle` 360도 회전. 보스 중심에서 `spinCenterGap` 3.5만큼 띄워 몸과 겹치지 않게 하고 그림·판정 모두 이 간격 제외. 길이는 맵에서 가장 먼 모서리까지 + `spinEdgeMargin` 2(`spinReachMapEdge`, 최소 `spinLength` 40, 사용자 지시 '맵 끝 안전지대 없음'). 속도는 `spinSpeedFromPlayer` 켜짐 = 기준 반경 `spinDodgeRadius` 6에서 가장 느린 캐릭터 이동속도 `spinDodgeSpeed` 2.55 x `spinDodgeRatio` 1.6(약 39도/초, 회전 약 9.3초, 사용자 결정 '회전만 절반'), 끄면 `spinDuration` 8초. 닿으면 `spinDamage` 20 임시, 재피격 `spinHitCooldown` 0.5초. 재배치 점프 중에는 시작하지 않고 착지를 기다림.
- 대형급 3종은 끝나면 사이클이 숨고르기로 넘어감. 남은 흔적·예고·기둥은 `BossPattern.ClearHazards`(포효·보스 사망·비활성화)에서 제거.
- 레이저·불길·포효 충격파 피해 경로는 보스 투사체와 같음(`BossPattern.HitPlayer`: 회피 무적·랜스 패링 적용, 포효 충격파는 패링 없이 무적만).
- `logCycle`(기본 끔)을 켜면 `[BossCycle] t=… 단계 패턴 페이즈` 로그.

### 대장 몬스터 (Enemy.BossUnit)
- `RunConfig.bossUnitPlans`(구간 하나 = 한 마리) + 피의 계약 `NightBossExtra`마다 `bossUnitExtraWindow`. 구간 1~2일 차 5~15초, 3~4일 차 5~10/12~15초. 밤 시작부터 잰 시간(게임 정지 시 멈춤, 밤 시작은 낮/밤 전환만 봄).
- 스폰 마감 `BossDeadline` = 밤 길이 - 대장 이동 시간 x `bossArrivalMargin` 1.3 (기본 15초, 질주하는 밤은 이동 시간 단축만큼 늦어짐). 마감이 지나면 남은 대장 즉시.
- 체력 x`bossUnitHpMul` 20, 이동 시간 x`bossUnitTravelMul` 2, 크기 `bossUnitScale` 2.08, 보라 색·발밑 오라, 넉백·밀침 면역, 감속은 적용, `bossIgnoreHitStall`로 맞아도 이동. 입구 도달 시 기지 -`bossUnitGateDamage` 10. 보상은 일반 밤 몬스터와 같음. 그리기 순서 `bossUnitSortingOrder` 3.
- `IsElite`가 아니라 엘리트 관련 배율은 적용 안 됨. 사냥 본능만 `Enemy.HuntKind`(엘리트 또는 대장 → Elite).
- 등장 알림 '대장 몬스터 출현!!' + 아이콘(special_icon_3), 화면 가운데 기준 y `bossUnitTextY` 170, 글자 `bossUnitFontSize` 40, 문구만 깜빡임. 등장음 [MHS] King_wave Sound.

### 포탑 (TurretSystem / Turret / TurretProjectile)
- 설정 `Resources/TurretConfig`, 그림은 `MonNyang/포탑 에셋 설정`.
- 발판 5곳: (1)(-11,-5.9) 석궁 50 / (2)(-3,-5.9) 끈적이 100 / (3)(-15,-11.9) 석궁 50 / (4)(-7,-11.9) 화룡포 300 / (5)(1,-11.9) 발리스타 200. 가격 x `RunStat.TurretCost`.
- 귀환 준비 시작 ~ 밤 끝: `Build_turret` 발판 그림 + 가격(부족하면 붉게), 발판 위 `buildStayTime` 1.5초 서 있으면 코인 차감 후 건설. 제작 게이지는 발판 모양 아래→위, 노랑(`gaugeColor`), 층 `gaugeSortingLayer` ForeGround / 6. 건설한 발판은 풀로 바뀌고 돌아오지 않음. 낮에는 발판을 풀 타일로 채움(실행 중에만). 보스전·무방비 캠프에 포탑·표시 철거. 물리 충돌 없음.
- 표적: 석궁·끈적이·화룡포는 `Enemy.PathProgress`가 가장 큰 밤 몬스터, 발리스타는 대장 우선 → 체력. 꺼진 풀 오브젝트·사라지는 중·맵 벽 밖 제외. 석궁 화살은 대상이 죽거나 다시 소환되면(`Enemy.SpawnSerial`) 추적 중지.
- 피해 = `turretBaseDamage`(25) x 캐릭터 공격력 x 배율(상점·젬·버프·아침 미적용). `Enemy.TakeTurretDamage`: 넉백·플레이어 기믹 없음, 생명의 일격 처치 수 제외, 드롭은 평소대로.
- 투사체: 화살(단일), 덩어리(포물선 → 반경 피해 → `SlowField` 3초, 감속 40% 중첩 없음), 대형 화살(일직선 무한 관통), 불덩이(폭발 반경 2 x2.0 + 화상 초당 x0.3 3초 + 바닥 불꽃 3초).
- 그림 크기 A 1.0 / B 0.95 / 발리스타 0.74 / 화룡포 0.86, 투사체 0.85 / 0.75 / 1.8 / 1.3. headOffset A 1.62 / 발리스타 1.77 / 화룡포 1.82, 끈적이 0. 대기 꾸물거림 끔(`idleAnimate` false). A·C·D 머리 그림은 회전 중심 아래 72/75/78px까지만 잘라 받침 깃발 하나만 보임.

### 군락 (ColonySystem / ColonyNest)
- 2~4일 차 낮(아침 선택 닫힌 뒤) `colonyCount`곳, 둥지 습격(`RunStat.ColonyRaid`)이면 `nestCount`곳·둥지 체력 x`raidNestHpMul`(1.5), 보상은 정상(`nestRewardMul`은 쓰지 않음). 오늘 파괴 수 `ColonySystem.BrokenToday`. 위치: 맵 벽 범위 - `colonyEdgeMargin`, 기지·둥지끼리 `colonyMinDist`, 캠프+6, 밤 길 4, 포탑 발판 4, 플레이어 10 밖.
- 둥지 그림 줄 = 그날 몬스터 종류(`colonyRowBySpriteType`), 크기 `colonyNestWidth` 6.6, `colonyNestFps` 0(첫 프레임 고정), 그림자 끔. 접촉 피해 없음. 앞뒤 정렬(`colonyDepthSort`): 둥지 발 선(+`colonySortLineOffset` 0.25)보다 위에 있는 몬스터는 그리는 순서를 둥지(1)보다 낮춰(0) 둥지 뒤로, 벗어나면 원래 순서로(`ColonyNest.LateUpdate`). 플레이어는 정렬 레이어가 달라 항상 둥지 앞. 파괴 시 경험치 구슬 `colonyExpMul`개 + 코인(Anj_Rock).
- 호위: `Spawner.SpawnDayMonsterAt`, 머리 위 붉은 stat_icon_1, 둥지에서 2.2~4.5 거리 무작위 자리, 대기 중 반경 1.2 안 서성임. 둥지 `colonyAggroRange` 진입·피격 시 무리 전체 추적. 대기 중 재배치 제외.
- 둥지 피해: 발사체·범위 공격(CombatUtil)·연쇄 번개·시너지 발사체만. 사냥 본능·처치 폭발·생명의 일격 처치 수 없음.
- 화면 밖 방향 표시는 HUD를 비켜 감: 위쪽 `markerTopKeep` 0.145(경험치 바·시간), 왼쪽 위 `markerKeepLeft` (0.115, 0.49)(처치 수·시계), 오른쪽 위 `markerKeepRight` (0.2, 0.54)(기지 체력·능력치 판), 모두 화면 대비. 표시는 HUD를 비켜 가는 닫힌 테두리 선 위로만 움직임(`markerSlideTime` 0.08, 최고 속도 `markerSlideSpeed` 초당 1500, 모서리 이어짐 `markerCornerBlend` 8도). 대상마다 정해진 표시를 씀(`EdgeMarkerSet`), 비슷한 방향끼리 순서 유지 `markerOrderHold` 0.4, 화면 안으로 `markerHideInset` 0.02 들어와야 꺼짐, 중간보스 5개 고르기에서 이미 떠 있는 대상 우선 `markerRankHold` 3.
- 표시: 화면 밖 방향 표시 `EdgeMarker`(군락·중간보스·기지 공용: 둥근 양피지 판 + 종류별 색 띠 + 판 가장자리 가는 선 + 가운데 그림·글자 + 바깥 세모 화살표. 판 위 무늬 그림 `markerRing`은 비워 둠(조이스틱 고리 Object_Panel_64는 어울리지 않아 뺌), 모양 값은 `RunConfig` '화면 밖 방향 표시' 칸. 색 띠: 군락 금색 `markerColonyColor` / 중간보스 빨강 `markerMiniBossColor` / 기지 초록 `markerBaseColor`. 같은 쪽에 여럿이 있어 겹치면 화면 테두리를 따라 서로 밀어내 나란히 놓음, 간격 `markerSpacing` 1.1, 판·그림·글자·화살표 전체 투명도 `markerAlpha` 0.62), 둥지 그림 크기 `colonyIndicatorIconScale` 1.05, 크기 `colonyIndicatorScale` 1.35배, 등장 문구 '어디선가 군락이 등장했다냥!'(노랑, 판 없이 글자만), 등장 효과음 없음(`colonyAppearSound` 비움).
- 귀환 준비 시작: 못 깬 둥지 소멸 + `NightHpAdd`에 `colonyPenaltyRate`(0.3) x 미처치 수(아침까지) + `colonyFailText` 문구(빨강) + [MHS] Warning, 호위 보상 없이 소멸.

### 캠프 비비기 처벌 (CampLoiterPenalty)
- 경고 영역은 캠프 바닥 타일(`loiterZoneTilePrefix` "TX Tileset Grass") 전체 범위, 못 찾으면 출입 금지 영역 + `loiterZoneWidth`.
- 낮에 영역 안에 머문 시간을 누적(밖에서도 줄지 않음). 그날 n번째 기준(`loiterThresholds` 20 → 10 → 5초)에 닿으면 처벌, 게이지 `penaltyStartGauge` 10. 처벌 중 영역 안 초당 +1, 밖 초당 −0.5, 상한 30, 0이면 해제되고 누적은 처음부터.
- 시작 유예 `loiterStartGrace` 30초(처음 영역을 벗어나거나 30초 지날 때까지 안 쌓음). 밤·귀환 준비·보스전에는 안 쌓임, 밤이 되면 누적·게이지·처벌·횟수 초기화. 상점 이용 거리 안은 예외.
- 효과(일반 몬스터만): 머리 위 Enemy_Eye, 발동 효과음 `penaltySound`(괴물 울음), 소환 위치를 화면 바로 밖으로(`penaltySpawnMargin`), 화면 밖 몬스터를 진행 방향 앞쪽으로 이동.
- 스택: 처벌 중 영역 안 10초마다 1스택, 최대 5. 스택당 새 일반 몬스터 최대 체력 +20%, 몸이 붉어지고 눈이 커짐. 해제(밤 포함) 시 `penaltyRecoverTime` 4초에 걸쳐 원래대로(남은 체력 비율 유지), 스택 초기화.
- 수치는 RunConfig "캠프 비비기 처벌".

### 낮 몬스터 은신 보관 (DayMonsterStash)
- 귀환 준비 시작(준비 없이 밤이 되는 경우 `BeginNight`) 때 낮 일반 몬스터·중간보스가 `hideFxTime` 0.6·`hideSinkDistance` 0.6만큼 가라앉으며 사라지고, 다음 아침 카메라 밖에서 같은 상태로 다시 추격. 보스전·새 판이면 비움.
- 일반 몬스터는 `Enemy.DayState`로 저장 후 풀에서 새로 꺼내 `RestoreDayState`. 중간보스는 `MiniBoss.HideForNight/Reappear`(무리·처치 수 유지), 비드론은 다시 나올 때 개별 추적.
- 제외: 밤 웨이브, 군락 호위.

### 성장·젬 (GemSave / GemCatalog)
- 저장 `Application.persistentDataPath/monnyang_save.json`(저장 버전 3). 수치·그림은 `Resources/GemCatalog.asset`(`MonNyang/젬 UI 에셋 설정`).
- 장착 젬은 `DayNightCycle.StartRun`에서 '젬' 출처로 적용(시작 리롤·시작 냥냥코인 바로 지급), 직후 보너스 선택 젬 개수만큼 `LevelUp.ShowBonus(N)`.
- 결과: `GameResultView.Show`(Quest Clear·Failed → 결과 패널). 다시하기 = 타이틀 캐릭터 선택, 나가기 = 타이틀 메인. 일반 젬 칸은 `resultGemBoxY` -197·`resultGemBoxHeight` 186·`resultGemCell` 110, 칸 가운데에 놓임.
- 보상: 클리어 `gemRewardClear` 4. 실패(사망·포기 같은 계산) = 버틴 밤 / `failNightsPerGem` 3 버림, 최대 `failGemMax` 2. 버틴 밤은 아침을 맞을 때 +1(보스 등장 뒤 증가 없음). 현재 흐름에서 버틸 수 있는 밤은 최대 4회라 실제 실패 보상은 최대 1개. 특수 젬 드롭: 클리어 10%, 실패는 버틴 밤 3 이상일 때 3%.
- 일반 젬 합성 1+1(장착 중 제외), 슬롯 9칸(분야별 처음 1칸, 클리어마다 1칸), 보관함 '전체 해제'. 필살기 위력 젬은 `retired`, 대신 '보너스 선택 젬'(`bonusPickPerGem` 1, 아이콘 normal_gem_13).
- 특수 젬: 증가 11종 균등 → 감소는 다른 능력치 중 균등, 옵션 범위 `specialUpOptions / specialDownOptions`. 획득 = 특수 합성(`specialCombineCount`개) / 결과 드롭, 구매 불가. 슬롯 `specialSlotCount` 3(처음 1칸 + 클리어마다 1칸), 같은 증가 옵션 중복 장착 불가. 재설정 `rerollCost` 10, 한 줄 잠금 x`lockCostMul` 2. 분해 1개당 `shardPerGem` 5(잠금·장착 중 불가). 무기·총알 크기 증가 옵션 15~25.
- 특수 젬 목록(보관함·재설정·분해) 정렬: 증가 옵션 분야 공격 → 생존 → 유틸, 그 안에서 같은 증가 옵션끼리(`specialUpOptions` 순서), 효과 큰 순, 얻은 순. 저장 순서는 바꾸지 않음(보기만 정렬).
- 특수 젬 옵션 표시(`OptionLine`): 따로 바탕을 깔지 않고 [▲▼][능력치 이름][값 오른쪽 맞춤], 나눔스퀘어라운드, 색 `upColor`·`downColor`. 목록 카드에는 젬 이름 줄이 없음(옵션 2줄만). 보관함 카드 = 스테이지 목록과 같은 밝은 판(`rowNormal`), 고르면 초록 판(`rowSelected`).
- 특수 젬 목록 스크롤은 줄 단위로 멈춤(`ScrollRowSnap`): 보관함 4줄(간격 144), 재설정·분해의 보유 젬 3줄(142), 분해 목록 4줄(108)이 칸 높이에 딱 맞음. 칸 크기를 바꾸면 목록 높이·간격도 함께 맞춰야 줄이 잘리지 않음.
- 젬 목록 스크롤 바: 목록 안쪽 오른쪽, 넘칠 때만 보임, 막대 끌기·바 클릭으로 이동, 목록 내용은 바 자리만큼 좁혀 젬 칸을 덮지 않음, 목록과 함께 켜지고 꺼짐(`GemCatalog.scrollBar*` 폭 18, 그림 비우면 slotDark·buttonBrown, 9분할 모서리를 폭에 맞춰 줄여 늘어나 보이지 않게). 보관함은 다시 들어오거나 탭을 바꾸면 맨 위부터.
- 장착 효과 표시는 능력치마다 인게임과 같은 계산의 최종값 하나(`TitleMenu.NetEffect`), 감소가 섞이면 빨간 글자.

### 능력치·상점 (StatCatalog / RunStats / UpgradeShop)
- 공통 정의 `Resources/StatCatalog.asset`: 16종, 상점 등급별 수치 14종, 골드 특수 선택지 9종, 가격 30 / +3 / 최대 60, 등급 확률 60/30/10, 특수 확률 0.3, 하한·상한(attackCdFloor 0.4, skillCdFloor 0.5, coinGainCap 0.4).
- RunStats: 출처(상점·젬·특수 젬·아침 선택지)별로 쌓는다. 이득은 모든 출처 합산 후 1회 곱, 손해(증가형의 음수, 감소형의 양수)는 하나씩 따로 곱. 최대 체력 = (100 + 고정값) x 배율. 아침 선택지 `Multiply`는 16종이면 변화량으로 바꿔 넣고, 그 외(스폰·엘리트·보스·밤)는 곱한다.
- 적용 지점: 보조무기 피해 `Bullet.HitDamage`, 받는 피해 `MainWeaponController.DamageTakenScale`, 무기·총알 크기 `Bullet.ApplyWeaponSize`(보조무기와 메인무기 기본 공격만), 최대 체력 `DayNightCycle.ApplyMaxHealth`.
- 상점: 카드 3장, 고른 뒤 [선택]에서 냥냥코인 지불. 나갔다 와도 같은 카드(리롤 없음), 사면 새 3장. 같은 능력치·같은 등급 중복 없음. 효과음은 RunConfig shopOpen/Buy/Click. 구매하면 카드 테두리가 빛나고 코인 수치가 `shopCoinCountTime` 0.4초 동안 줄어듦. 코인이 모자라도 [선택]은 눌리며(색만 어두움) 버튼 좌우 흔들림(`shopFailShake`) + 실패음, 구매·코인 변화 없음. 표지 104x40(발바닥 `shopSignPawSize` 18), '상점 열기 [F]' 240x56(`shopPromptAlpha` 0.6).

### 레벨업·전투 기믹
- 선택 규칙(`LevelUp.Next`): 17의 배수 = 소모품만 → 5의 배수 = 무기만 → 짝수 = 무기 1장 보장 + 무작위 / 홀수 = 모두 무작위. 무작위 칸은 `consumableSlotRate`(0.15)로 소모품, 아니면 무기·기믹. 낼 카드가 없으면 소모품.
- 기믹 칸 제한: 한 판에 `gimmickSlotLimit` 4종까지(무기·소모품 제외). 4종을 가지면 이미 가진 기믹만 나오고, 모두 최대면 무기·소모품으로 채움. 보너스 선택·리롤도 같음(`LevelUp.Next`에서 거름). 버리기·교체 없음. 화면 칸 4개(`gimmickSlotCount`·`gimmickColumns`). 테스트 모드 '전투 기믹 카드 올리기'는 제한 없음(화면에는 앞 4개만).
- 선택지에서 뺀 카드(데이터 유지, `LevelUp.IsRemoved`): 공격력·쿨타임·스태미나·이동속도 증가, 무기 강화, 무기 숙련.
- 전투 기믹 15종: 효과 `GimmickCards`, 매 프레임 처리 `GimmickRunner`, 수치·그림 `Resources/GimmickCatalog.asset`. 피해 기믹은 `ModifyHit`/`AfterHit`, 보스 피해는 기존 TakeDamage(1회 상한)를 거침. 메인무기 확정 후 보조무기 공격은 회피 반격·생명의 일격을 쓰지 않음. 밀어내기·위기 탈출은 뺐음(카드를 만들지 않음, id·필드는 자리 번호 때문에 남김. `escapeBlinkSpeed`만 되감기 무적 깜빡임에 씀).
- 날려 보내기 3단계(`LaunchedEnemy`): 플레이어 공격으로 죽은 일반·엘리트·밤 몬스터의 그림 복사본이 플레이어 반대쪽으로 돌며 `launchDistance` 3/4/5 날아가 `launchHits` 1/2/3마리를 맞힘. 속도 `launchSpeed` 18, 판정 반경 `launchHitRadius` 0.6, 피해 = 메인무기 기본 피해 x`launchDamageMul` 1 x 캐릭터 공격력(피해 증가 적용), 넉백은 날아온 방향. 동시에 `launchMaxActive` 10개까지. 대장·중간보스는 날아가지 않고, 맞으면 피해만. 맵 벽·텐트 울타리 앞에서 멈춤. 번개·폭발·날아온 적에 죽은 적은 날아가지 않음. 각성 헤비보우건 칼날 중량탄 처치는 날아감(`SynergyProjectile.countsChainHit`).
- 되감기 1단계(`RewindCard`, 아이콘 `Rewind_Icon` = 상점 회중시계 + 파란 화살표 고리, 256px·밉맵): `Player.Die`에서 가로채 `rewindSeconds` 3초 전 위치·체력(최소 최대 체력 x`rewindMinHealthRatio` 0.3)으로. 위치와 체력만 되돌리고 나머지 상태·몬스터는 그대로. `rewindSampleInterval` 0.1초마다 기록, 낮밤 전환·한 번에 `rewindBreakDistance` 8 넘는 이동이면 비움. `rewindFreezeTime` 0.15초 멈칫 → `rewindPlayTime` 0.65초 동안 기록을 거꾸로 이동(조작 불가 `Player.ControlLocked`·무적·몸 충돌 끔, timeScale은 그대로) → 머리 위 "되감기!" + 무적 `rewindInvincibleTime` 1초. 연출: 화면 회색 + 휨·색 번짐·가장자리 어두움(`ScreenGray`), 거꾸로 도는 도트 시계와 되짚어 갈 길의 고양이 발자국(`RewindFx`, 그림 `Rewind_Clock`·`Rewind_MinuteHand`·`Rewind_HourHand`·`Rewind_Paw`, 발자국 `rewindPawSize` 0.8·`rewindPawSpacing` 0.85·`rewindPawSide` 0.22, 시계 가운데는 캐릭터가 보이게 비움), 잔상, 도착 고리(`SpriteFx.RewindArrive`). 소리: `[MHS] Rewind`(되감는 동안)·`[MHS] Rewind_End`(도착), 배경음은 `rewindBgmStopTime` 0.12초에 걸쳐 늘어지며 멈췄다가 도착하면 멈춘 자리부터 `rewindBgmResumeTime` 0.45초에 걸쳐 돌아옴(`AudioManager.HoldBgm`·`ReleaseBgm`). 쓰면 카드가 사라져 칸이 비고 그 판에는 다시 안 나옴. 「세탁 중!」·기지 함락·포기하기에는 발동하지 않음. 레벨업 창 등이 열린 순간에 죽으면 닫힌 뒤 발동. 욕심쟁이의 가방·집중은 피격으로 셈.
- 시간 정지 5단계(`TimeStop`, 수치 `GimmickCatalog` '17. 시간 정지'): 1~4단계 = `timeStopInterval` 60초마다 저절로 발동, 정지 `timeStopDuration` 3/4/5/6초. 얻은 순간부터 세고 단계가 올라도 이어서 셈, `timeStopWarnTime` 3초 전부터 머리 위 아이콘 깜빡임 + 3·2·1. 완성 「시간의 주인」 = 보관 슬롯(Q·클릭)으로 직접 사용, 정지 8초, 쿨타임 `timeStopCooldown` 60초(풀린 순간부터, 쿨타임 감소 영향 없음), 완성 즉시 사용 가능. 완성하면 슬롯을 판 끝까지 차지: 들어 있던 소모품은 사라지고 보관형 4종은 선택지에 안 나옴. 「세탁 중!」이면 발동 안 함(자동 발동은 그 회를 건너뛰고 다시 60초).
- 시간 정지의 시간 관리: `Time.timeScale`은 그대로 두고, 적 쪽 스크립트가 `TimeStop`의 시계(`StopClock`: time·deltaTime·fixedDeltaTime·Wait)를 읽음. `Mob` = 일반·엘리트·둥지·모든 생성·게임 시계·낮밤·포탑과 투사체 → 완전히 멈춤 / `MiniBoss` = 중간보스·밤 대장 → 정지 내내 `timeStopBossSpeed` 0.5배 / `Boss` = 최종 보스와 투사체·장판·불길·레이저·포효 제한시간 → 앞 `timeStopFinalSlowRatio` 40%만 0.5배, 이후 제 속도 / `World`(= `Mob`) = 배경(나뭇잎·모닥불·구름·상점 주인·바닥 코인)과 플레이어 몸을 떠난 공격. 정지를 쓰지 않은 판에서는 Unity Time 값과 `WaitForSeconds`를 그대로 씀. **적 쪽 코드를 새로 쓸 때는 `Time.*`·`WaitForSeconds` 대신 해당 시계를, 적의 이펙트는 `using (new TimeStop.FxScope(시계))` 안에서 만들 것.** 멈춘 몬스터는 접촉 피해가 없고 플레이어가 밀 수 없음(`Enemy.Stopped`), 마비·화상 시간도 함께 멈춤.
- 시간 정지 중 플레이어 공격: 몸에 붙은 것(칼·창·방패·위성 무기)은 그대로 움직이고, 몸을 떠난 것은 멈춤(`ShotHold`). 이미 날던 것은 그 자리, 정지 중 쏜 것은 `timeStopShotDistance` 1.6~3만큼 나아가다 멈추고, 풀리면 원래 속도로 날아감. 검기·검풍·화살비·던진 창과 강철 영역·폭탄 통·두꺼비·미끼도 멈춤. 번개·조준 사격처럼 날아가지 않는 즉시 공격과 경험치·코인 줍기는 그대로. **새 투사체·설치물은 `TimeStop.World` 시계(속도로 나는 것은 `ShotHold`)를 쓸 것.** 멈춘 공격도 충돌은 켜져 있어 보스가 걸어와 닿으면 바로 맞음.
- 시간 정지 중 피해: 중간보스·밤 대장·최종 보스는 움직이므로 바로 피해를 입음(`TimeStop.NotStored`, 넉백은 없음, 최종 보스 상한 그대로). 멈춘 대상(일반·엘리트·둥지)은 각 `TakeDamage` 입구에서 `TimeStop.Store`로 타격을 쌓고(증가·번개 적중 수는 맞힌 순간 기준), 풀리는 순간 맞은 순서대로 같은 `TakeDamage`에 하나씩 넣음. 체력이 0이 되면 남은 타격은 버리고 처치 효과는 1번. 넉백·히트스톱 없음, 피해 숫자는 대상마다 합계 1개(`timeStopNumberScale` 1.8배), 흔들림은 1번. 풀에서 다시 나온 몬스터는 `Enemy.LifeSerial`로 구분. 되감기가 터지면 쌓인 피해를 넣고 정지를 푼 뒤 되감음(`ReleaseNow`), 플레이어 사망·게임 종료·다시 시작·최종 보스 등장은 피해를 버리고 바로 풂(`Cancel`). 정지 중 미룬 일(중간보스 소환, 재배치)은 `OnRelease`로 풀릴 때 함.
- 시간 정지 연출(`TimeStopScreen` + 셰이더 `TimeStopScreen.shader`, 수치 `timeStopWave*`·`timeStopDial*` 등): 플레이어에서 파동이 퍼지며(0.45초) 색이 뒤집힌 보라 화면 → 회색 화면, 플레이어 둘레에 남은 시간만큼 밝은 시계 고리. 풀릴 때 파동이 퍼지며 원래 색(0.35초). 최종 보스가 제 속도로 돌아오면 보스 몸만 원래 색으로 돌아옴(`timeStopBossColorTime` 0.3초, 보스 투사체·장판은 회색). 플레이어는 회색(`timeStopPlayerColor`를 켜면 원래 색), 화면 UI는 원래 색. 배경음은 테이프가 늘어지듯 멈췄다가 풀리면 이어서 재생(`timeStopBgmStopTime` 0.3초·`timeStopBgmResumeTime` 0.35초, 되감기와 같은 `HoldBgm`).
- 완성형 카드(`GimmickCards.CompletionCards`) = 처치 폭발·연쇄 번개·시간 정지. 마지막 단계(단계 배열 길이)에서 완성 효과가 켜지고, 그 단계를 고르는 카드는 수치 대신 완성 효과를 강조색으로, 보유 칸은 "완성"으로 표시. 완성하면 레벨업 창이 닫힌 뒤 시너지 팝업과 같은 모양의 팝업(`SynergyPopup.ShowCompletion`, 게임 멈춤). 「세탁 중!」이면 완성 효과도 멈춤.
- 처치 폭발 5단계(확률 10/20/30/40/100%). 1~4단계 = 처치한 공격 피해 x`explodeDamageMul` 0.5, 연쇄 없음. 완성 「연쇄 폭발」 = 죽은 적 최대 체력 x`explodeHpRatio` 0.5(상한 `explodeDamageCap` 150, 피해 증가 미적용), 폭발로 죽은 적도 `explodeChainDelay` 0.06초 뒤 폭발(처음 폭발 뒤 최대 `explodeMaxChain` 5번). 폭발은 대기열로 한 프레임 `explodePerFrameMax` 8개까지, 폭발 그림은 모든 폭발 자리에 나옴(동시에 `explodeFxMax` 12개까지는 연기·파편 포함, 넘으면 불꽃 그림만), 소리 = 폭탄 통 폭발음 x`explodeSoundVolume` 0.4(최소 간격 0.05초). 연쇄 폭발의 처치는 흔들림·히트스톱 없음. 둥지·최종 보스·포탑·폭탄 통·각성 시너지 처치는 폭발하지 않음.
- 연쇄 번개 적중 수(`GimmickCards.CountChainHit`): 총알·근접·범위 공격과 각성 헤비보우건 칼날 중량탄(`SynergyProjectile.countsChainHit`)만 셈. 관통 섬광·칼날 연사·섬광 돌격 폭발·천지 가르기는 세지 않음. 번개는 맞은 적이 아닌 `chainRadius` 4 안의 다른 적에게만 가므로, 적이 하나뿐이면 횟수가 차도 나가지 않음(벼락 횟수에는 포함).
- 연쇄 번개 완성 「벼락」 = 번개가 `thunderEvery` 3번 발동할 때마다 화면 안에서 현재 체력이 가장 높은 적(최종 보스·둥지 포함)에게 벼락 1개. 내부 쿨타임 `thunderCooldown` 0.5초: 그동안 연쇄 번개는 그대로 나가고 벼락만 막힘, 조건을 채우면 1번만 보관했다가 쿨타임이 끝난 뒤 첫 번개 때 떨어짐. 피해 = 메인무기 기준 피해 x`thunderDamageMul` 3(사냥 본능 합산, 보스는 1회 상한), 반경 `thunderRadius` 1.5. 연출 = 화면 위에서 내리꽂는 굵은 번개(`thunderBoltWidth` 6) + 땅 충격(`thunderImpactSize` 5.5) + 흔들림 `thunderShake` 0.22 + 번쩍임 `thunderFlash` 0.3 + 폭탄 통 폭발음 x`thunderSoundVolume` 0.7(`thunderSound`를 넣으면 그 소리). 화면에 적이 없으면 횟수를 유지하고 다음 번개 때 다시 찾음. 처치 폭발이 완성이면 번개·벼락 처치도 폭발하고, 폭발은 번개를 부르지 않음.
- 회피 반격 = 회피 시작부터 `dodgeCounterWindow` 2초 동안 모든 적중 피해 +30/40/50%(합산). 다시 구르면 2초로 새로 채움. 발동 중 능력치 판의 공격력 값이 합산된 초록 글자로 바뀌고 효과 줄에 '회피 반격 +N% x.x초'가 나옴(표시만, 피해 계산과 별개).
- 보호막은 `Player.TryBlockHit`(랜스 패링 다음)과 말벌 접촉에서 막고, 깨진 직후 `shieldBreakInvincible` 1초 무적(사용자 지정, 매 프레임 들어오는 접촉 피해도 막기 위함). 이 무적과 되감기 무적은 `Player.IsInvincible`에 포함. 반격 본능은 무기 5종 우클릭 동작에서 발동.
- 생명의 일격은 준비된 뒤 처음 적중한 판정 1개에만(관통 투사체면 그 1발이 맞힌 적 모두, 범위면 그 1회, 여러 발이면 처음 1발).
- 레벨업 화면 `LevelUpView`(1920x1080 새 캔버스), 기존 판넬·카드는 투명하게 남아 클릭 처리용. 짝 무기 카드는 오른쪽 위 메인 무기 아이콘 + 금빛 반짝임. 설명·단계 글자만 나눔스퀘어라운드 EB. 카드 `cardSize` 300x410·`cardY` -231(카드 아래 끝이 판넬 나무 테두리 안쪽), 무기 칸 `weaponBoxPosition` y 316.5·`weaponSlotSize` 88·`weaponSlotGap` 18x30, 기믹 칸 `gimmickBoxPosition` y 110.5·`gimmickSlotSize` 76, 묶음 판 안쪽 여백 `slotBoxPadTop` 18·`slotBoxPadBottom` 14. 칸 안 아이콘은 투명 여백을 뺀 실제 그림 기준으로 가운데 맞춤(`CenterIcon`, 크기 `slotIconFill` 0.66, 위치 `slotIconOffset` 0,1). 장비 칸·묶음 판은 무늬 없는 네모(`slot`·`box` = Object_Panel_56, `slotBorder` 12, 묶음 판 색 `boxTint`), 칸 레벨은 어두운 이름표 위 굵은 글꼴 `slotLevelFontSize` 24, MAX·완성은 금색 `slotLevelMaxColor`. 구분선 `dividerSize` 700x45(원래 비율), 세로 위치는 기믹 칸 아래 끝과 카드 위 끝의 한가운데로 자동 계산. 설명은 모두 20px(4줄까지), 괄호 안내 `cardNoteFontSize` 17, 설명 폭 `cardDescWidth` 0.84. 소모품 카드 아래 칸은 '즉시 사용' 또는 '보관 [Q]'(`ExtraCards.IsKept`).
- 카드 문구 수치: 대검·랜스 공격력은 실제로 맞는 피해(`criticalDamage`), 연사 간격은 소수 둘째 자리, 쌍검 개수는 쌍둥이 무기 포함. 회피 반격·생명의 일격은 메인무기를 얻은 뒤 메인무기 공격에만 붙는다고 표시.
- 메인무기 안내 창 `mainWeaponPanelWidth` 780·`mainWeaponPanelPaddingY` 34·`mainWeaponPanelScale` 0.8.
- 활성 기믹 표시 `GimmickBuffBar`(한계 돌파·되감기·생명의 일격·집중·회피 반격·반격 본능, 시간 정지 예고. 회피 반격과 시간 정지 예고만 숫자 표시), 우클릭 쿨타임 표시 위 또는 `buffHeadOffsetY`.

### 피해 규칙·넉백
- 피해 증가(공격력 능력치·한계 돌파·음식·집중·회피 반격·사냥 본능)는 합산 후 한 번 곱: 기본 x (1 + 합). 필살기 버프·테스트 배율·보조무기 피해 배율은 따로 곱. 생명의 일격 추가 피해에는 증가 없음.
- 정밀 저격·강철의 영역은 `CombatUtil.DamageInCircleSplit`. 처치 폭발 기준은 생명의 일격 추가분 제외. 각성 시너지 피해는 `GimmickCards.SynergyDamage`(피해 증가만).
- 넉백: 공격별 확률(`GimmickCatalog` knock*), 거리 = `knockbackBaseDist`, 같은 몬스터 `knockbackCooldown` 0.5초. 보스 면역, 중간보스 확률 x`miniBossKnockbackMul`. 연쇄 번개·각성·폭탄 통은 넉백 없음.
- 보조 활 인식 범위 = scanRange x `Scanner.subBowRangeScale`(1.5).

### 타격감 (HitFeedback / CameraShake)
- 수치는 전부 `Assets/Resources/WeaponSynergyData.asset`의 '화면 흔들림'·'타격감'·'화면 전체 번쩍임' 칸.
- 등급 `HitFeedback.Play(등급, 위치, 대상)`: 약타(흔들림·히트스톱 없음) / 강타(흔들림 0.07, 히트스톱 0.04초) / 극타(0.25, 0.08초). 강타·극타는 공격 1회당 첫 적중 때 1번. 좌클릭 기본 공격은 강타여도 화면을 흔들지 않음(`Bullet.SetGrade`·`FirstHit`·`Play`의 shake 인자 false).
  - 강타: 쌍검 R 돌진, 활 화살비, 중량탄(튕기는 중량탄 포함), 정밀 저격(흔들림만 0.25, 쏠 때마다), 대검 내려찍기·저스트·R, 랜스 꽂힘·패링, 칼날 연사(칼날 전체에서 첫 적중). 이 중 중량탄·대검 내려찍기·칼날 연사는 흔들림 없음.
  - 극타: 관통 섬광, 쌍검 각성 경로 폭발, 엘리트·대장·중간보스·메인 보스 처치(화면 안일 때만, 흔들림은 엘리트·대장 `shakeElitePower` 0.04 / 보스류 `shakeBossKillPower` 0.15, 연달아 처치해도 더해지지 않음). 비드론은 무리의 마지막 1마리만. 천지 가르기는 정지 해제 때 흔들림 1번만, 히트스톱 없음.
  - 나머지(보조무기, 기본공격, 대검 해방 베기, 포탑, 기믹)는 약타.
- 피격 표시(몬스터·중간보스·보스·둥지 공통): 옅은 흰 플래시(최대 `flashStrength` 0.4에서 0.12초 동안 서서히 0) + 찌그러짐(가로 1.2·세로 0.8, 0.1초), 같은 대상은 0.3초 간격. 셰이더 값만 바꾸고(`HitSprite.mat`, `MiniBossSprite.shader`) 몸 색·크기·충돌체는 그대로. 메인 보스는 플래시 x`bossFlashRate` 0.5·찌그러짐 x`bossSquashRate` 0(없음). 플래시는 그림에 함께 그려진 반투명 바닥 그림자를 빼고 적용. 셰이더 값은 매번 지금 그림의 텍스처와 함께 넣음(`HitFeedback.Write`. 텍스처 없이 넣으면 그림 전체가 흰 판으로 그려짐).
- 처치: 일반은 작은 파편(`killShardSize`) + 0.45초 페이드아웃, 엘리트·대장·중간보스는 큰 파편(`killShardBigSize`).
- 히트스톱: timeScale 0.02, 실제 시간 기준, 끝난 뒤 0.3초 무시. 다른 곳이 timeScale을 바꾸면 물러남.
- 흔들림: 게이지 제곱 x 0.35, 초당 3 감소. 히트스톱 중에는 흔들지 않고 게이지 유지. `CameraShake.Play`의 시간 값은 쓰지 않음.
- 화면 번쩍임: 최대 밝기 0.6, 끝난 뒤 0.5초 무시, 줄이기를 켜면 x0.3.
- 플레이어 피격(`PlayerHitFeedback`, 수치는 같은 에셋의 '타격감: 플레이어 피격' 칸): 피해가 실제로 들어간 자리에서 등급을 1번 부름. 경상 = 일반·엘리트·밤 몬스터 접촉(붉은 플래시 + 몬스터와 같은 흰 번쩍임·찌그러짐 `playerLightPunch` + 불꽃 `playerSparkSize` 1.2 + 옅은 테두리 `vignetteLight` 0.1, 흔들림 없음) / 중상 = 중간보스 접촉·말벌(플래시 + 약한 흔들림 + 테두리 0.25) / 치명 = 최종 보스 접촉·모든 패턴(플래시 + 강한 흔들림 + 테두리 0.45). 히트스톱·추가 무적 없음, 피해량 그대로. 회피·패링·보호막·무적으로 막으면 아무것도 나오지 않음.
  - 플래시 `playerFlashTime` 0.12초·간격 `playerHitInterval` 0.3초. 흔들림은 `playerShakeCooldown` 1초에 1번(등급별로 따로 셈), 계속 닿아 있으면 처음 1번만(`contactBreakTime` 0.5초 떨어지면 다시), 도트 피해는 흔들림 없음, 포효는 자체 흔들림이 있어 피격 흔들림 없음. 같은 프레임의 공격 흔들림과는 더하지 않고 큰 쪽.
  - 붉은 테두리: 피해가 이어지는 동안 유지, 멈추면 `vignetteTime` 0.3초에 사라짐. 체력 `lowHpRatio` 30% 이하면 `vignetteLowHp` 0.12 유지. 캔버스 순서 -8(HUD 아래), 저격 조준 중에만 조준경(26) 위인 27이고 진하기 x`vignetteScopeMul` 0.15(어두운 화면이라 같은 값도 훨씬 붉어 보임). 흰 번쩍임을 쓰려고 게임 시작 때 플레이어 그림 재질을 `HitSprite.mat`으로 바꿈. 되감기 재생 중·사망·승리 때는 지움.

### 행동 피드백 (수치는 `RunConfig` '행동 피드백', 소리는 `SfxCatalog`)
- 보물상자(`RewardBox`): `chestDropHeight` 1.8에서 떨어져 한 번 튀고 등장음. 다 내려앉은 뒤부터 열 수 있음. 착지 별빛·먼지(`chestDustSize`)와 다가갔을 때(`chestGlowRange` 3칸) 바닥 마법진(`chestGlowSize` 2.65·`chestGlowOffsetY` 0.15)은 상자 뒤에 그림. 마법진은 고리 한 장을 크기·위치 고정으로 두고 밝기만 오르내림(`chestGlowPulse` 0.3·`chestGlowPulseSpeed` 3), 상자가 흔들리는 동안 유지되다 뚜껑이 열릴 때 꺼짐(순서 `SpriteFx.BehindChest`: 플레이어 순서 5를 더한 값이 상자 -10·그림자 -11보다 작아야 함). 닿으면 `chestShakeTime` 0.4초 흔들림 → 열림음·열림 → 빛 터짐·코인이 튀어나옴(`Coin.Burst`, `chestCoinFlyTime` 0.3초). 화면 흔들림·게임 멈춤 없음. 상자는 중간보스 무리의 마지막 개체를 처치했을 때만 나옴(`MiniBossDirector`, 군락은 상자 없이 구슬·코인을 바로 흩뿌림). 닫힌 상자의 움직임은 시간 정지 중 멈춤.
- 획득음(`AudioManager.PlayPickup`): 코인·경험치가 횟수를 함께 셈. 이어서 주울 때마다 `pickupScale`(반음 단위, 도레미파솔라시도)을 한 음씩 올라 높이 1.0 → 2.0, 끝 음 유지, `pickupComboReset` 1.2초 쉬면 처음 음. 한꺼번에 주우면 `pickupSameGap` 0.07초 간격으로 `pickupQueue` 5개까지 이어서 냄(그보다 많으면 버림). 실제로 난 소리만 한 음씩 셈. 최소 크기 `pickupMinVolume` 0.6. 코인은 `RunConfig.coinSound`, 경험치는 Exe_Get 칸의 소리. 코인이 늘면 화면 코인 수치가 커졌다 돌아옴. 경험치 반짝임은 0.25초에 `pickupSparkLimit` 6개까지.
- 레벨업(`ActionFeedback`): 카드 창·연속 레벨업·시너지/완성 팝업·아침 선택지·상점이 모두 닫힌 뒤 1회 = 빛 고리 + 흔들림 `shakeWeakPower` + `levelPushRadius` 2.5칸 안의 낮 일반 몬스터를 `levelPushDistance` 0.8칸 밀어냄(`Enemy.PushAway`, 엘리트·대장·밤 웨이브·추격 몬스터·중간보스·보스 제외). 시간 정지 중이면 밀어내기만 풀릴 때 1회. 시작 전 보너스 선택은 제외. 예약은 `LevelUp.Show`에서 함.
- 카드: 레벨업 카드는 고르면 테두리 빛(`UiGlow`), 소리 없음. 아침 카드는 마우스를 올리면 1.03배 + 소리, 고르면 빛·확정음 뒤 `morningPickDelay` 0.2초(실제 시간)에 적용되고 그동안 다른 카드·리롤 막음.
- 포탑 건설: 게이지가 차는 동안 `buildTickInterval` 0.4초마다 틱, 완성하면 먼지 + 완료음(테스트 모드 '전체 건설'은 소리·먼지 없음).
- 기지 피격음, 기지 체력이 최대의 `baseLowHpRatio` 30% 이하가 되면 경고음(수리해도 한 판 1회).
- 군락: 때릴 때 나무 타격음(Nest_Hit), 파괴되면 큰 파편(`colonyDebrisSize`) + 화면 안일 때 흔들림 `shakeStrongPower`.
- 회피: 잔상을 `dodgeGhostInterval` 0.04초마다(메인무기 강제 이동은 제외). 메인무기 스킬 쿨타임이 끝나면 버튼 반짝임, 소리 없음(쌍검 각성은 돌진이 모두 충전됐을 때, `MainWeaponSkillButton`).
- 그 밖의 순간 소리: 보호막 깨짐(Shield_Break), 연쇄 번개가 1마리 이상 맞을 때(Chain_Lightning), 날려 보낸 몬스터 착지(Launch_Land), 의뢰 성공·실패(`MorningQuest.PlayResult`, 낮 끝·아침 소리와 겹치지 않게 `questSoundDelay` 0.7초 뒤), 기지 함락(Base_Fall), 중간보스 등장 문구(Mini_Appear, 땅이 낮게 울리는 소리), 중간보스·밤 대장 쓰러짐(Big_Dead, 처치음에 더함. 비드론은 마지막 1마리만), 캠프 철수(Camp_Withdraw). 일부러 소리를 비운 곳: 군락 등장, 메인무기 스킬 준비, 저격 조준·탄피.
- 밤 시작음(`BeginNight`), 아침 전환음(`BeginMorning`, 마지막 날 아침 포함. 아침 선택지를 열 때 레벨업음은 내지 않음).

### 메인무기
- 수치는 `Resources/MainWeapon/MainWeapon_0~4`(`MainWeaponData`)만 사용(보조무기 레벨 표와 `Weapon` 값은 읽지 않음). 처음 값은 `MonNyang/메인무기 데이터 만들기`. 기본값 = 분리 직전 전환 직후 실제 값(아이루, 카드·상점·젬 0), `attackSpeedGrowth`·`cooldownGrowth` 1.0.
- 실행 시: 피해 = 데이터 기본 피해 x 캐릭터 공격력 x 레벨업 공격력 카드, 공격속도 = 성장 x 캐릭터 공격속도 x 스태미나 카드 x 능력치·버프(상한 `attackSpeedMax` 2.0), 쿨타임 = 성장 x 캐릭터 쿨타임 배율 x 쿨감 카드 x 능력치·버프(하한 `attackCooldownMin` 0.4), R = 데이터 쿨타임 x SkillCooldownFactor(하한 `skillCooldownMin` 0.5). 캐릭터 배율은 한 번만.
- 공격속도 적용(동작·간격 ÷ 배율): 쌍검 1·2단 동작·`stepDelay`·3단 회전, 활 화살 간격, 헤비보우건 경량탄 연사 간격·중량탄 발사 후 대기, 대검 들어 올리기·내려찍기·후리기, 랜스 찌르기와 `thrustInterval`·각성 `gsStepInterval`.
- 쿨타임 적용(대기·충전 x 배율): 쌍검 3단 후, 활 부채꼴 충전, 헤비보우건 탄 충전, 대검 원위치·다음 기본 공격(`baseCooldown`), 랜스 3연 후·각성 3단 후, 5종 R.
- 고정: 쌍검 백대쉬 충전, 랜스 패링, 대검 저스트 구간·`recoverTime`, 헤비보우건 탄 변경·은신, 랜스 R 낙하, 대검 R 차지 단계, 무적.
- 능력치 카드(`Gear`)는 메인무기를 건너뜀. '무기 스킬 모드 중' 표시는 `MainWeaponController.SkillModeActive`(이동 배율·스킬 받는 피해만).
- 무기·총알 크기 배율: 보조·메인 쌍검 거리, 대검 기본 공격 범위·판정, 메인 랜스(`LanceHold`, 패링 방패는 그대로), 헤비보우건 경량탄 궤적·각성 칼날 중량탄, 보조 대검 배치(`Bullet.OrbitScaled`)에 적용.

### 메인무기 시너지·이펙트
- 설명 문구는 `WeaponSynergyData.asset`의 entries. 문구 속 {차지감속}·{칼날발수}·{칼날수}·{튕김}·{돌진수}는 `Describe`가 실제 수치로 바꿔 표시.
- 대검+랜스 공명 「차지 이동」: 기를 모으는 동안 이동속도 x`chargeMoveSpeedRate` 0.5로 이동 가능(회피는 불가, 피해 감소 없음). 공명이 없으면 제자리.
- 쌍검+활 공명 「추격의 깃털」: 베기마다 검풍(`FireSwordWind`, `SwordWindFx`) 1발. 폭 `swordWindSize` 1.5, 판정은 그림의 0.8배, 사거리 6·속도 15·베기 피해 x0.5, 1명 적중.
- 각성 전용 연출(수치는 '무기 이펙트' 칸): 쌍검 3타 `DualWhirlAwaken`·`DualSpinBurst`, 헤비보우건 발밑 충격파 `HeavyShock`·연사 연기와 불꽃 `HeavyBlast`(`Muzzle` 안), 랜스 찌르기 발 뒤 먼지 `LanceBackWind`. 대검 먼지 `GreatDust`는 각성과 관계없이 모든 공격.
- 이펙트 시트 자르기(`SpriteFx.Refit`): 시트에서 이어진 그림 덩어리를 찾아 줄·칸에 배정하고 자기 덩어리만 그림(옆 칸·옆 줄이 섞이지 않음). 화면 크기를 유지하려고 옛 칸 폭을 `RowWidth` 표로 둠. 타이틀에서 `Warmup`이 미리 잘라 두고(시트 분석은 다른 스레드, 자르기는 한 프레임에 `RunConfig.fxWarmupBudget` 4ms씩), 덜 끝났으면 게임 시작 때 이어서 함. 이미 나뉜 스프라이트는 `Soften`으로 가장자리만 부드럽게(보스 땅 불길·발자국), 고리 그림은 `Recut`.
- 공격 범위 원(활 화살비·랜스 강철의 영역·대검 내려찍기): `UiCircleSprite.CreateRange`(옅은 채움 + 테두리 + 안쪽 가는 줄, `RunConfig` '무기 공격 범위 표시' 칸). 색은 무기마다 정한 색 그대로, 투명도에 `rangeAlphaScale` 2.2를 곱함.
- 붉은 조준 원(Object_effect_1 첫 줄: 화살비·강철의 영역 위치 지정, 폭탄 통 범위, 보스 돌진 예고): 원본 투명도가 네모난 얼룩으로 져 있어 고리 안쪽 채움을 고르게 다시 칠함(`SpriteFx.EvenCircleFill`, 가운데 진하기 `fxCircleFillCenter` 0.8).
- 각성·공명 피해의 최종 보스 피해 증가: `GimmickCards.SynergyDamage`를 호출하는 쪽에서 적용(천지 가르기, `SynergyProjectile.bossIncrease`를 켠 관통 섬광·칼날 연사). `DamageBoss` 안에서는 하지 않음(섬광 돌격 폭발은 `HitLine`에서 이미 적용). 칼날 중량탄은 적용 안 함.
- 헤비보우건 탄 이름은 화면·인스펙터 모두 '중량탄 / 경량탄'.
- 랜스 패링 성공 `SpriteFx.Parry`: 별 폭발 + 퍼지는 고리 하나 + 양옆 불꽃 + 옅은 발밑 먼지 (방패 그림은 쓰지 않음).
- 랜스 강철의 영역 충격파: 꽂힐 때 `SpriteFx.LanceImpact`(땅 터짐·금·충격 고리·먼지), 파장마다 `SpriteFx.LanceWave`(퍼지는 고리·가장자리 먼지·땅 금). 색은 `zoneWaveColor`.
- 쌍검 각성 회전 베기 마무리(`SpriteFx.DualSpinBurst`): 충격 고리 + 칼바람 `awakenSpinBurst` 8개 + 바깥 둘레에서 칼바람과 함께 흩어지는 작은 반짝임 `awakenGlintCount` 5개(`awakenGlintSize` 0.55, `awakenGlintDrift` 0.6, `awakenGlintAlpha` 0.85). 캐릭터 위에는 그리지 않음.
- 쌍검·활 각성 R 연출(`SpriteFxAwakenSkill.cs`, 그림만. 수치 = `WeaponSynergyData` '각성 R 스킬 연출'): 피해·판정·무적은 `MainWeaponController`에 있고 연출과 무관.
  - 쌍검 「섬광 돌격」: 출발 때 발밑 고리 + 화면 곳곳에 푸른 번개 `lightningCount` 3줄기 → 돌진 중 몸 주위 전기 → 경로에 지직거리는 전기 → `slashDelay` 뒤 경로를 따라 하늘에서 번개 `dashBoltCount` 6줄기가 `dashBoltTime` 0.2초 동안 차례로 내리꽂힘 → 도착 지점 굵은 번개(`dashBoltFinish` 1.9배, 캐릭터 뒤). 번개 줄기 = `LightningBoltFx`. 검기·초승달·칼바람은 겹쳐 보여 어색하다는 사용자 의견으로 쓰지 않음.
  - 활 「관통 섬광」: 활 끝 조준 고리와 빨려 드는 빛줄기 `beamChargeRays` 7개, 화면 어두워짐 `beamDim` 0.25 → 발사 섬광(`beamMuzzleSize` 4.6) → 빛에 싸인 화살(`beamAuraSize` 7) + `beamRingGap` 2.4마다 뚫고 간 고리 + 금빛·흰빛 두 겹 줄기(`beamWakeWidth` 2.2 / `beamWakeCore` 0.8) → 반짝임 `beamWakeGlints` 12개.

### 헤비보우건
- 탄을 다 써도 자동으로 다른 탄으로 바뀌지 않는다(우클릭으로만 변경).
- 캐릭터 아래 탄창 게이지: 잔탄은 네모 탄창(중량탄 한 칸 = 한 발, 경량탄 `rapidSegments` 10칸), 탄 변경·쿨타임은 둥근 막대. 위치는 `gaugeBelowHpBar`(기본 켬)로 매 프레임 체력바 아래(`gaugeHpGap` 0.05), 그리는 층은 플레이어 층.
- 왼쪽 잔탄 표시는 네모 판(`HeavyAmmoHud.MagazineSprite`) + 탄창 칸, 숫자는 나눔스퀘어라운드 EB + 검정 외곽선. 랜스 스택 표시는 둥근 판(`PillSprite`).
- R 정밀 저격: 사거리 `sniperRadius` 2, 스코프 렌즈 지름을 피해 지름에 맞춤(`scopeFitRange`, `scopeRangeFit` 1), 어둠 그림 바깥 어둠 판 4장(`darkEdges`), 어두움은 Firing·Idle에서도 0.25초에 걸쳐 끝까지. 소리: 조준 시작음 없음(`scopeInSound` 비움), 발사 `[MHS]HeavyBow_R_Shoot`를 `sniperShotSoundStart` 0.5초부터, 한 발 뒤 `shellDropDelay` 0.6초에 `[MHS]HeavyBow_R_Reload`(마지막 탄 뒤 없음), 종료음 없음(`scopeOutSound` 비움).

### 아침 선택지 (MorningChoice)
- 21장(성장 6 / 도전 7 / 지옥 8), 수치 `RunConfig.morningCards`. 제거 14장(끝없는 밤·무거운 배낭 포함)은 `retired`(데이터 유지, `Rework` 끝에서 표시).
- 도전 목표 없는 카드(생포 의뢰·엘리트 토벌)는 '의뢰: 이름 (오늘)'. 엘리트 토벌 조건·보상은 밤 시작 때 해제(`RunStats` tag "elite_hunt" + `MorningQuest.onNightStart`).
- 욕심쟁이의 가방(greed_bag): 오늘 낮 이동속도 x`greedMoveSpeedMul` 0.85·회피 쿨타임 x`greedDodgeCdMul` 1.5(손해, tag "greed_bag"). 목표 낮 피격 0회 = 플레이어 체력이 실제로 줄면 실패(최대 체력 변화로 깎인 것 제외, `MorningQuest.Tick`이 낮 동안 감시) → 즉시 조건 해제·'가방 터짐'·배너 "가방을 잃어버렸다냥...", 보상 없음. 낮 끝 성공 시 조건 해제 + 플레이어 주변 코인 `greedSuccessCoin` 120 흩뿌림. 연출은 `Backpack Frames/Backpack_00~11`(원본 Backpack.png를 칸별로 잘라 알파 32 미만 제거한 사본, `morningCards.greedBagFrames`): 진행 중 = 0번 그림 1장 고정(크기 고정 `steady`, 크기 `greedBagSize` 1.6)이 캐릭터 뒤를 졸졸 따라오며 통통 튐(플레이어에 붙이지 않은 별도 오브젝트, 의뢰 tick에서 갱신): 처음 자리·높이 `greedBagOffset` 0.6,-0.2, 캐릭터와 `greedBagFollowDistance` 0.6보다 벌어지면 `greedBagFollowSharpness` 8로 따라옴, `greedBagSnapDistance` 4 넘게 멀어지면 바로 옆으로, 움직이는 동안 초당 `greedBagHopRate` 3.5번 높이 `greedBagHopHeight` 0.35로 깡총(멈추면 하던 깡총만 마저 착지), 캐릭터 쪽을 바라봄, 캐릭터보다 아래(앞)에 있으면 캐릭터 앞에·아니면 뒤(`greedBagSortingOffset` -1)에 그림. 실패 = 원래 가방을 바로 지우고 같은 자리·방향에서 3~11번(흔들림→금→터짐→흩어짐, `greedBagBurstFps` 12, 크기 x`greedBagBurstSizeMul` 1 = 들고 다니던 크기 그대로), 성공 = 원래 가방을 바로 지우고 같은 자리에서 반짝임 후 사라짐(`greedBagShineFps` 8), 보스 등장·새 판은 가방만 치움.
- 세탁 중!(wash, 메인무기 있을 때만): 오늘 낮 `RunStats.SealGains` = 규칙 능력치 16종의 이득(증가형 양수·감소형 음수·더하기 양수, 출처 무관)과 레벨업 전투 기믹(`ExtraCards.Level`이 `IsStatCard`면 0) 봉인, 손해는 유지. 낮 끝(귀환 준비) 봉인 해제 + '아침 선택지' 출처 영구 공격력 +`washAtkAdd` 0.08·스태미나 +`washStaminaAdd` 0.06·쿨타임 -`washCdrAdd` 0.04·이동속도 +`washMoveAdd` 0.2. 보스 등장·새 판은 `onCancel`로 봉인만 해제. 판 표시 '봉인 중' → '완료'.
- `RunStats.Multiply/Add`의 tag 인자 + `RemoveTag`로 의뢰 조건을 기간과 관계없이 즉시 지움.
- 아침 선택지는 2·3·4일 차 3회. 5일 차(LastDay) 아침은 선택지 없이 「아침이 밝았다냥!」 배너 후 바로 낮(아침 전환·NightsSurvived +1은 그대로).
- `lastDayBan` 데이터·코드는 유지(5일 차 선택지가 없어 현재 쓰이지 않음): 기지 수리, 공병 고양이, 둥지 습격, 우두머리 현상금, 질주하는 밤, 피의 계약, 배수진, 무방비 캠프.
- 지옥 누적 클리어 보상: 클리어 시 그 판에서 고른 지옥 수(`MorningChoice.UsedHellCount`)로 `morningCards.hellClearGemTable` {0,0,1,2}(넘으면 마지막 값)만큼 특수 젬 확정 지급 + 맹수의 분노를 골랐으면 `beastClearSpecialGem` 1 더함(`MorningChoice.BeastClearGems`). 실패는 없음. 기존 10% 드롭과 별도. 결과 화면 특수 젬 판에 아이콘을 한 줄로 전부 표시(4개 확인).
- 맹수의 분노: 대가 보스 체력 x1.25, 보상은 클리어 특수 젬(즉시 레벨업 삭제).
- 배수진: 기지 최대 체력 `lastStandBaseHp` 10 고정(`NightDefense.FixedBaseMaxHp`, 새 판에 0), 현재 체력도 그 이하로. 보상 '아침 선택지' 출처 영구 공격력 +`lastStandAtkAdd` 0.20·공격속도 +`lastStandStaminaAdd` 0.15. 대장 1마리 입구 도달(-10)이면 실패.
- 무방비 캠프: 포탑 영구 봉인·철거, 보상은 이 판 상점 등급 확률 `openCampTierRate` 40/40/20·골드 특수 선택지 `openCampSpecialRate` 0.45로 덮어씀(`MorningChoice.OpenCampShop`, StatCatalog 기본값 60/30/10·0.3은 그대로).
- 양동 작전(feint): 고른 뒤 매일 밤 `FeintNight`가 `feintSpawnInterval` 1초마다 1마리, 동시 `feintMaxAlive` 20 이하. 위치 = 카메라 화면 테두리 바로 바깥(`OffscreenSpawn.Edge`, 여유 `feintSpawnMargin` 1.0), 맵 밖이면 다른 방향. 그날 낮 몬스터(엘리트 없음, 낮 풀 pool 0) 체력 x`feintHpMul` 0.5·속도 x`feintSpeedMul` 0.91, 밤 몬스터 취급이라 밤 몬스터 체력 증가(`RunStat.NightHpAdd`: 피의 계약·둥지 습격 실패)와 밤 이동속도(`RunStat.NightTravelTime`: 질주하는 밤)도 받음(소환 때 적용), 플레이어 추격(`Enemy.FeintChaser`, `Spawner.SpawnFeintChaserAt`). 코인 없음·경험치 구슬 1개. 은신 보관·`RePostion` 제외, 포탑은 밤 웨이브만 노려 자동 제외. 아침 전환(`NightDefense.ClearNight`)에 보상 없이 소멸. 보상 = 추격 몬스터 경험치 + 리롤 `feintRerolls` 3(고르는 즉시 + 이후 아침마다 `MorningChoice.OnMorning`, DayNightCycle 아침 전환에서 호출). 리롤은 `LevelUpReroll` 하나를 레벨업·아침 선택지가 같이 쓰고, 상점·젬(`RunStat.Rerolls`)도 같은 곳에 더함. 디펜스 몬스터 감속은 삭제.
- 가벼운 무장(light_armor, 메인무기 있을 때만): 고르는 즉시 메인이 아닌 `Weapon` 오브젝트 전부 `SetActive(false)` + `WeaponSynergy.DisableAll`(이미 켜진 공명·각성 끔, 이후 `Evaluate` 막힘). 레벨업 보조무기 카드는 `LevelUp.IsLocked` → `LevelUpView`에서 검게(`GimmickCatalog.cardLockedColor`) 선택 불가, `Item.OnClick`도 무시. 세 장 모두 잠기면 무작위 한 장을 소모품으로 교체. `LevelableWeapons`가 빈 목록(무기 손질·엘리트의 행진 대상 없음). 회피: 쿨타임 `lightDodgeCooldown` 1.0초 고정 x 리스크 증가만(`RunStats.PenaltyScale`, 상점·젬 감소 무시), 거리 x`lightDodgeDistanceMul` 0.5, 무적 `lightDodgeInvincible` 0.2초. 능력치 판 회피 쿨타임도 `Player.DodgeCooldownNow`.
- 기지 수리 등장: 기지 체력 < 현재 기지 최대 체력.
- 능력치: `TurretCost`(공병 고양이 x0.7), `NightTravelTime`(질주하는 밤 1/`rushSpeedMul` 1.4), `MiniBossHealthToday`(현상금 x`bountyHpMul` 1.5), `MiniBossBounty`(1보다 크면 그때 새로 나온 무리를 현상금 대상으로 표시), `BaseMaxHp`(현재 사용 카드 없음, 배수진은 고정값), `NightHpAdd`(피의 계약 0.3), `NightBossExtra`, `EliteScale`(엘리트의 행진 x1.5). 생포 의뢰 공격력 -25%는 손해로 따로 곱.
- 의뢰 판정 `MorningQuest`: 도전 카드를 고르면 의뢰 1개(목표·판정 시점·성공/실패 처리). 판정 = 낮 끝(귀환 준비 시작) 또는 밤 끝(아침 전환), 아침마다 줄 삭제, 보스 등장 시 판정 없이 삭제. 능력치 판 효과 영역 '의뢰: 이름 (진행)' 진행 주황 / 성공 초록 / 실패 회색(`questColor` 등), 목표 없는 카드는 기간(`Quest.period`: 생포 '아침까지', 엘리트 토벌 '낮 동안', 그 밖 '오늘'), 현상금은 대상이 나오기 전 '등장 전'. 아침 선택지가 떠 있는 동안 화면 위 타이머는 숨김(제목과 같은 자리). 카드 문구 ▲ '목표/성공', ▼ '조건/실패'(`MorningChoice.Q`).
- 둥지 습격: 목표 둥지 2곳 파괴('둥지 n/2'), 낮 끝 판정, 성공 코인 +`raidBothBonusCoin` 50(지갑 직접), 실패 손해는 기존 못 깬 곳마다 밤 체력 +30%.
- 우두머리 현상금: 그날 새로 나온 무리만 대상(`Group.bounty`, 은신 후 재등장 무리 제외), 체력 x1.5·공격 x`bountyAtkMul` 1.2(`Group.attackMul`, 실패 뒤에도 유지), 머리 위 표식 `bountyMarker`(Day Risk 현상금 수배지). '무리 n/m', 낮 끝 판정. 대상 무리 전멸 시 상자 코인 x2 + 레벨업 1. 실패 시 표식·현상금만 해제. 대상이 하나도 안 나오면 '대상 없음'(보상·손해 없음).
- 질주하는 밤: 밤 몬스터 이동속도 +40%(대장 포함), 목표 오늘 밤 기지 피해 0(`NightDefense.DamageHits`), 아침 판정 성공 시 기지 입구 주변 코인 `rushSuccessCoin` 150 흩뿌림(`ColonyNest.Scatter` 재사용). 밤 코인 2배 삭제.
- 카드 아이콘: Day Risk 시트(성장 6·도전 7·지옥 8, `DayRisk_<id>` 21장)를 `morningCards.cardIcons`로 연결, 없으면 기존 능력치 아이콘. 신규 4장(greed_bag·wash·feint·light_armor) 모두 시트 아이콘 사용.
- 피의 계약 = 레벨업 4·코인 200 / 밤 체력 +30%, 밤마다 대장 +1(2~3일 차 아침에만).
- 카드 그림은 레벨업 카드와 통일(lv_card 틀, 등급 색 이름표, 효과 아이콘 = `MorningChoice.CardIcon`, 없으면 등급 아이콘, 줄 카드는 `morningCardIconSize` 100). 이름은 이름표 가운데 한 줄(등급 아이콘 없음, 공백을 줄바꿈 없는 공백으로, 글자 칸 = 이름표 폭 - `morningNamePadding` 44, 길면 글자 축소). 아이콘 아래 lv_divider 구분선(`morningDividerSize`, `morningIconDividerGap`), 줄 사이에도 같은 선(진하기 `morningRowDividerAlpha` 0.6, 0이면 끔, 줄 간격 `morningRowGap` 16). 아래 단계판 자리에 등급 이름(`morningTierFont` 26, 등급 색 x `morningTierShade` 0.6). 보상·성공 줄 글자는 진한 초록(`morningRowRewardTextColor`), 대가·실패 줄은 붉은 글자. 내용은 브리핑형 줄(`MorningChoice.AssignRows`): 이름표(효과·조건·목표·성공·보상·대가·실패, 색은 `morningRow*Color`, 아이콘 칸 `morningRowIcons`는 비어 있으면 글자만) + 내용. 성장 = 효과, 도전 = 조건/목표/성공/실패 또는 조건/보상, 지옥 = 대가/보상(패배 줄 없음). 줄바꿈은 문구의 `\n`(문장·구절 단위)에서만, 구절 안은 끊지 않음. 카드 안 모든 줄이 같은 글자 크기(`morningRowFontMax` 21 → `morningRowFontMin` 15, 가장 긴 구절이 내용 폭 × `morningRowTextFill` 0.95 안에 들고 전체 높이가 맞을 때까지 줄임). 최소 크기에서도 안 들어가면 낱말 단위 자동 줄바꿈으로 전환(괄호 안·부호 숫자는 붙임, `KeepTogether`). 문구는 2026-12-07 사용자 통일 문구. 낮에 끝나는 효과는 '(낮 동안)'으로 표기. 줄 묶음 폭 `morningRowWidthRatio` 0.82(이름표가 카드 테두리 밖으로 안 나가게), 이름표 58x30. 위쪽 등급 안내 띠는 없음. `morningCardSize` 320x530, `morningCardSpacing` 340. 이전 보상/위험 칸(`morningSplitMin`)은 줄이 없는 카드에만 쓰임. 잘림 방지 `UiFitHeight`(`morningContentHeight` 860).
- 저주받은 금화: 레벨업 카드는 항상 3장(`LevelUp.CardSlots`), 고를 수 있는 카드가 `RunStats.LevelUpChoices`(`cursedChoices` 2)장이 되게 무작위 카드를 잠금(`LevelUp.IsLocked`, 가벼운 무장과 같은 검은 표시·선택 불가, 리롤마다 다시). 카드 문구 '레벨업 카드 1장 잠김'.
- Day Risk 시트(`Day risk.png`, 2172x724, 1206 두 번째 교체 그림): 21장 자르는 영역을 그림 테두리(알파 기준)에 맞춰 줄 순서대로 다시 잡음(스프라이트 이름·ID 유지), 최대 텍스처 크기 4096. 그림을 바꾸면 영역을 다시 잡아야 함.
- 검수 상태(2026-12-07): 21장 전부 상태값으로 카드 설명대로 작동 확인(등장 조건 포함). 성공 경로도 직접 조작해 확인 — 엘리트 토벌 코인 5, 현상금 전멸 시 상자 x2·레벨업 1·낮 끝 Success, 둥지 습격 2곳 Success·코인 +50·밤 체력 손해 없음, 맹수의 분노 클리어 특수 젬 +2(지옥 2장 1 + 분노 1), 가벼운 무장 회피 거리 2.0·무적 0.2초·쿨타임 1초.

### HUD·글꼴
- 글꼴: `RunConfig.panelFont` = 나눔스퀘어라운드 EB(`RunUI.ApplyPanelFont`). MHS FONT에는 나눔스퀘어라운드 TTF(B/EB/L/R)만 남음. 픽셀 글꼴(neodgm)은 레벨업 제목·이름표 등 일부에 유지.
- 좌측 상단: 킬 수(Kill x 5), 그 아래 냥냥코인(`coinCounterOffset` 118,-132, `coinFontSize` 34, `coinOutline` 1.5 두 겹), 시계 (70,-235), 일차 글자 (70,-321). HR(Level) x -38.4.
- 오른쪽 위 기지 체력 판: `baseHpPanelOffset` (-10,-112), 크기 300x110, 배율 0.8, 아이콘 52, 글자 22, 투명도 0.45. 게이지(높이 24, `BuildBar`): 틀 Object_Panel_53 / 채움 = 60%(`baseHpMidRatio`) 초과 초록 69, 이하 노랑 67, 30%(`baseLowHpRatio`) 이하 빨강 68 / 빈 칸 70을 어둡게 / 채움 위아래 빛·그늘, 25% 눈금, 깎인 만큼 어두운 붉은 자국이 `baseHpTrailDelay` 0.3초 뒤 줄어들고 다 줄면 꺼짐(채움 모서리 밖으로 비치지 않게 한 칸 안쪽). 도트 굵기 `baseHpBarEdge` 2.5. 피격 시 붉게 번쩍 + 흔들림(`baseHitPanel*`).
- 능력치 판: `statPanelOffset` (-10,-208), `statPanelScale` 0.8, 폭 300, 줄마다 [아이콘][이름 …… 값], 머리글 앞 발바닥. '밤: 몬스터 체력 +N%' 줄은 밤 체력 증가가 있을 때만. 줄이 많아 `statPanelMaxHeight` 370을 넘으면 `statPanelMinShrink` 0.65까지 줄여 아래 기술 버튼을 가리지 않음.
- 하단 버튼: 회피 (-13,19) / 필살기 (-31,19) / 무기 스킬 (-49,19), 배율 0.7(`buttonScale`, `skillButtonScale`), 글자 나눔스퀘어라운드 EB. 보관 슬롯은 `AlignSlot`이 회피 버튼에 맞춤.
- 'N일차 낮/밤' 배너: y 170, HUD 안 하위 캔버스 정렬 90(표시 중 다시 적용).
- 체력바: 게임 시작 때 `Follow`가 플레이어 자식 월드 캔버스 `Health World Canvas`로 옮김(가장 위 정렬 층 JOY STICK, 순서 100).

- 경험치 바는 설정 창 막대와 같은 금테 그림(`expBarBack`·`expBarFill`, 테두리 두께 `expBarSlice` 8.75). 비우면 예전 그림.
- 반투명 양피지 판(능력치·기지 체력·메인무기 해금 안내)의 글자는 둘레에 밝은 테두리(`panelTextHalo`, `panelTextHaloSize` 2)로 뒤가 비쳐도 읽힘. 판 투명도는 그대로. 메인무기 해금 안내는 레벨업·아침 선택지·상점·결과 창이 열려 있으면 숨었다가 닫힌 뒤 이어서 나옴.

### UI 공통 규칙
- 화면 용어: 공격속도·공격 쿨타임('스태미나'·'공격 속도' 안 씀), 회피('구르기' 안 씀), 체력('생명력' 안 씀), 냥냥코인 획득량, 중간보스('우두머리'는 카드 이름 '우두머리 현상금'만), 군락, 젬 관리·젬 전문가. 줄바꿈은 구절 단위.
- 경고 문구: 본문과 떨어진 줄에 빨갛고 조금 작게(`GemCatalog.warningColor / warningFontScale / warningGap`). `ConfirmPopup.Show(본문, 경고, 확인 글자, ...)`는 판 높이를 줄 수에 맞춰 자동 계산.
- 큰 글씨 외곽선: `RunUI.Label`은 불투명 검정, 30 이상이면 `SoftOutline`(8방향, 두께 최대 2.5). 작은 글씨인 '빈 슬롯'·'[E]'·'Shift / Space'·레벨업 칸 레벨은 `directions` 16. 필살기·회피 버튼 판은 `RunUI.Smooth`로 부드럽게 줄인 복사본(도트 그림을 0.5배로 줄이면 테두리 굵기가 들쭉날쭉했음).

### 시계
- 시침 = 하루(낮 100 + 밤 80) 한 바퀴(낮 0→200°, 밤 200→360°, 귀환 준비 중 정지), 분침 = 낮/밤 각각 한 바퀴.
- 시계판 둘레 `Clock Zones` = 코드로 찍는 도트 고리(`UiCircleSprite.CreateClockRing`, 도트 크기는 시계 그림과 같음, 지름 `clockZoneSize` 1.2 = 37도트, 두께 `clockRingThickness` 3.5도트). 낮 = 노랑, 밤 = 남색, 낮과 밤의 경계로 갈수록 주황·보라(`clockRingSteps` 4단계), 바깥 진한 테두리 + 밝은 줄 + 안쪽 그늘. 색·세기는 `RunConfig` '시계 둘레 낮·밤 고리' 칸.
- 시계 밑 글자 나눔스퀘어라운드 EB, `clockFontSize` 20, 외곽선 `clockLabelOutline` 1.

### 타이틀 (TitleMenu)
- Title 씬이 열리면 `TitleMenu` 자동 생성(Canvas 아래 Title Bgm·Title BG만 남음, 배경 효과는 TitleAmbience). 흐름: 메인 메뉴(플레이·젬 관리·설정·나가기) → 캐릭터 선택 → 스테이지 선택 → 출발(페이드 후 Main). ESC·[돌아가기]로 한 단계씩 뒤로.
- 타이틀 배경은 비율을 지켜 키워 화면을 꽉 채움(`titleFillScreen`, 여유 `titleFillMargin` 1.02). 끄면 예전처럼 좌우 검은 띠.
- 메인 메뉴 아래 가운데 고지 배너 "몬스터냥터는 비공식 팬 게임으로, CAPCOM과 무관합니다."는 항상 표시한다(삭제 금지).
- 데이터 `Assets/Resources/MenuCatalog.asset`(문구·능력치 점수·스테이지·설정 탭·기본 볼륨·배치·색·고지 문구). 스프라이트 재연결은 `MonNyang > 메뉴 UI 에셋 설정`.
- 캐릭터 이름: 미케루·치카부·도스도스·휘청휘청. 해금은 PlayerPrefs(UnlockGaza/UnlockBowa/UnlockWigller), 잠긴 캐릭터는 실루엣·이름·해금 조건만 보이고 [다음] 막힘. companyName은 AILEE(의도된 변경).
- 스테이지는 1번 '깊은 숲 캠프거점'만 플레이 가능(대표 이미지 `Stage_Image_1.png`), 데이터 없는 항목은 비어 있음. 별점·평가 UI 없음.
- 캐릭터 선택: 가운데 카드(`carouselCenter` -335,10) 뒤에 부드러운 초록 빛(`cardGlowColor`·`cardGlowSize` 26), 오른쪽 능력치 판 `infoCardPosition` (555,5)·`infoCardSize` 620x770(테두리와 겹치지 않음). 양옆 카드 대사 최소 글자 `sideQuoteMinFontSize` 20.
- 스테이지 선택: 왼쪽 목록, 오른쪽 상세(대표 이미지, 주요 등장 몬스터 = `stages[].monsterIcons`, 클리어 보상 = `GemCatalog` 실제 보상 값, 개수·확률은 표기하지 않고 '일반 젬', '특수 젬'만), 아래 가운데 선택한 캐릭터 판. 목록 줄 = 작은 그림(잠긴 줄은 자물쇠) + 번호·이름. 대표 이미지와 작은 그림에는 나무 테두리(`woodPanel`에서 나무만, `stageFrameBorder`). 몬스터 칸 `stageIconSize` 96, 그림은 칸의 `stageIconFill` 0.62, 칸 그림은 무늬 없는 네모 `slot` = Object_Frame_2(캐릭터 화면의 초상화·필살기 칸도 같음, 테두리 `slotBorder` 12), 보상 칸 `stageRewardSlotSize` 72·그림 `stageRewardFill` 0.74·특수 젬만 x`stageSpecialGemScale` 1.4(그림 둘레 여백 보정), 목록 끝 `bossIconCount` 1칸은 보스라 붉은 칸. 권장 레벨·설명은 데이터가 비어 있으면 숨김.
- 설정은 사운드 탭(배경음·효과음, 저장 키 BgmVolume/SfxVolume)과 그래픽 탭(화면 흔들림 세기 끄기/50%/100% 기본 100%, 화면 번쩍임 줄이기 켜기/끄기 기본 끄기, 저장 키 ScreenShakeScale/ReduceScreenFlash). [적용]해야 저장, [기본값] 50%/50%. 실제 배경음 볼륨 = 설정값 x `bgmOutputScale` 0.45(인게임) / `titleBgmOutputScale` 0.45(타이틀) x 곡별 `volume` x 밤 `nightBgmVolume`.
- 스테이지 미리 불러오기(`TitleMenu.PreloadRoutine`): 타이틀이 뜨고 `preloadDelay` 1초 뒤 스테이지 씬을 뒤에서 불러와 두고 출발하면 바로 전환. 고를 수 있는 스테이지가 모두 같은 씬일 때만 동작(다른 씬이 생기면 자동으로 꺼짐). 끄기 `MenuCatalog.preloadStage`.
- 배경음 목록은 `Resources/BgmCatalog.asset`(전투 = Stage_1_Battle_Bgm_1~3·최종 보스전·승리·패배·타이틀. Stage_2_Battle_Bgm_1~3은 다음 스테이지용으로 파일만 두고 연결 안 함). 곡 파일의 불러오기 방식은 Compressed In Memory(새 곡을 넣을 때도 같게. Decompress On Load면 곡마다 약 0.26초 멈춤). 곡마다 실제 소리가 나는 구간 `start`~`end`(초, 0.05초 단위 음량 -45dB 기준)만 재생해 앞뒤 무음을 건너뜀. 곡을 바꾸면 `start`·`end`도 새로 재야 함. 전투(`AudioManager`) = 무작위, 같은 곡 연속 없음, `end`에 닿으면 바로 다음 곡(0.5초 대기 `BgmEndDelay`는 곡 중간에 멈춘 경우에만). 최종 보스전(`PlayBossBgm`, `DayNightCycle.BossStarted` 때) = 전투곡이 `bossFadeOut` 1.2초에 줄고 Boss_Bgm_1이 `bossFadeIn` 4초에 걸쳐 커짐, `end`에 닿으면 바로 처음부터 반복, 승리·패배 곡이나 새 판에서 끝. 승리·패배(`PlayResultBgm`) = 전투곡을 끄고 전용 재생기 `resultBgmPlayer`(밤 먹먹한 필터·레벨업 필터 없음)로 한 번만, 끝나면 조용함. 예전 승리·패배 효과음 곡(Game_Win·Game_Lose)은 겹치지 않게 틀지 않음. 타이틀(`BGM_FadeIn`) = 실제 소리가 끝난 때부터 `titleLoopDelay` 3초 뒤 반복. Main 씬 캐릭터 선택 대기곡은 없앰(지금 흐름에서는 쓰지 않는 화면). `Main.unity`에 옛 `bgmClip`·`WaitingbgmClip` 줄이 남아 있으나 읽지 않으며 씬을 저장하면 사라짐.
- 곡별 음량 `BgmCatalog` Track.volume: 체감 음량(LUFS)을 -13.4에 맞춤 — Stage_1 전투 1·2·3번 0.84 / 0.85 / 0.83 (연결 안 한 Stage_2 1·2·3번은 0.88 / 1 / 0.83, 구간 0.45~173.9 / 0.05~159.9 / 0.1~178.55) / 최종 보스전 0.92 / 승리 0.82 / 패배 0.84 / 타이틀 0.78. 곡을 바꾸면 LUFS를 다시 재서 고침.
- 밤 배경음: 먹먹함 `nightBgmCutoff` 1300Hz, 음량 x`nightBgmVolume` 0.6(`DayNightCycle.UpdateBgmFilter`). 승리·패배 곡에는 적용 안 함.
- 효과음 목록은 `Resources/SfxCatalog.asset`(이름 칸 40개: 클립 여러 개면 무작위·볼륨·높이 범위). 전체 연결표는 Docs/SFX_LIST.md. 메뉴 'MonNyang/효과음 빈 칸 연결'은 빈 칸만 채움. 이름 칸이 아니라 설정 에셋에 바로 연결된 효과음의 크기는 `SfxCatalog.clipGains`(파일별 크기 보정, 없으면 1). 새 사운드 묶음 371개는 `Assets/Audio/SFX`(GameEffects150·RPG80·KenneyRPG·CozyUI·Amplified). 효과음 크기는 체감 크기(0.2초 묶음 최대, A보정과 K보정의 평균 dB)로 맞춤: 배경음 약 -20 기준, 전투 타격·획득 -27~-29(원본이 작아 최대 볼륨), 버튼 -26, 알림·스킬 -21~-24, 보스 -19~-21. 새 소리를 넣을 때도 이 범위로. 옛 `sfxClips`(Main.unity)는 읽지 않음. 높이를 바꾸는 소리(몬스터 피격 0.9~1.3 무작위, 획득음)는 전용 재생기 `pitchChannels` 16개에서 하나씩 냄(일반 재생기는 늘 높이 1).
- 같은 효과음 동시 재생은 `sfxMaxVoices` 4개까지. 시작 후 `sfxVoiceTime` 0.4초(더 짧은 소리는 그 길이)까지만 '재생 중'으로 셈. 대검 칸은 `neverMerge`: 방금 난 클립과 합쳐질 때 다른 클립을 골라 냄(내려찍기 바로 뒤 후리기 소리가 빠지지 않게).
- 효과음 겹침 제한(`AudioManager`, `sfxLimit`): 같은 소리는 `sfxSameGap` 0.04초 안이면 합치고, `sfxSameWindow` 0.35초 안에 반복되면 x`sfxSameDecay` 0.75씩 줄임(최소 `sfxSameMin` 0.35). 동시에 `sfxFullVoices` 2.5개를 넘는 만큼 효과음 전체를 낮추고 초당 `sfxDuckRelease` 3으로 되돌림.
- 게임 시작 `GameLaunch`: 출발 시 선택 저장, Main 씬에서 기존 캐릭터 버튼 클릭 실행. Main 씬을 에디터에서 바로 실행하면 기존 캐릭터 선택 화면(테스트용).
- 결과 화면 다시하기: 선택을 지우고 타이틀의 캐릭터 선택 화면으로 간다(마지막 캐릭터가 골라진 상태, 바로 재시작하지 않음). 나가기는 타이틀 메인 메뉴.
- 인게임 ESC 옵션 = 타이틀 [설정] 화면 그대로(`TitleMenu.InGame`, `Option.useTitleSettings` 켜짐): 뒤판 반투명(`inGameBackdropColor` 알파 0.8), 열려 있는 동안 낮에만 인게임 배경음 먹먹하게(`inGameBgmMuffleCutoff` 1200Hz, 열 때 바로, 닫을 때 `inGameBgmMuffleFade` 0.25초. 배경음 필터는 DayNightCycle이 정하고 밤 먹먹함이 걸려 있으면 추가 없음. 효과음·타이틀은 해당 없음), 정렬 순서 `inGameSortingOrder` 100. 돌아가기·ESC = 적용 안 한 변경 취소 후 재개, 적용 = 저장. 슬라이더는 바로 들림(인게임 배율 `bgmOutputScale`). 예전 옵션 판(씬의 Option Panel)은 끈 채로 남김.
- [포기하기](돌아가기 오른쪽, 아이콘은 예전 해골 버튼 그림) = 예전 해골 버튼과 같은 동작: 확인 창("정말로 포기할 거냥?") 뒤 체력 0 → 사망과 같은 실패 흐름. 게임 시작 전(캐릭터 선택 화면)에는 숨김.

### 맵·타일·연출
- 화면 바탕(`GroundLook`, 수치는 `RunConfig` '화면 바탕 다듬기', 판정 영향 없음): 전체 대비 +8·채도 +10(`gradeContrast`·`gradeSaturation`, URP 후처리라 UI는 그대로), 풀밭의 넓은 얼룩(경계 없이 서서히, `groundToneAlpha` 0.05, 크기 `groundToneSize` 7, 판마다 모양이 다름), 캠프 둘레 그늘(`campEdgeAlpha` 0.14·`campEdgeWidth` 2.4), 캠프 바닥에 섞는 색 `campFloorBlend`. 땅 타일이 두 층에 나뉘어 있어 ForeGround 1에 그림(타일 층 사이에 두면 네모나게 잘려 보임). 캐릭터 그림자는 땅 타일보다 아래 층이라 보이지 않던 것을 `playerShadowLayer` ForeGround·`playerShadowOrder` 5로 올림.
- 맵 나뭇잎: 시작 때 `RunConfig.mapLeafSets` 5종 중 하나만 그 판 내내 흩날림(`leaf_effect.png`에 cherry, whitepetal, ginkgo, blossom 줄 추가, 기존 green ID 유지).
- `Grass_path.png` 20칸(PPU 223, Point, 압축 없음), 타일 `Tile Palette/Grass Path/`, TP Grass 팔레트 아래 줄. transform으로 1 x 1칸(세로 약 7% 늘림).
- 길 타일 2x2: `Object_Ground_Path_2/3_2x2_*`(기존 ID 유지), transform으로 1칸(_2 3.33배, _3 2배) + LockTransform(회전 불필요, 사용자 결정). 에셋 `MHS Tile/Path/길 직선 A·B 2x2 (왼쪽 아래 등).asset`, Pal 팔레트 A: x 5~6, B: x 8~9.
- 식생 랜덤 배치(`MapDecorGenerator`, 수치·그림 묶음은 `MapDecorConfig`): 하나씩 흩뿌리지 않고 같은 종류끼리 모인 무리(`patches` 14종 = 가운데 식물 `core` + 둘레 풀 `fringe`)로 심음. 순서 = 나무 밑동 둘레(`underTree`) → 무리 `patchCount` 44개(간격 `patchSpacing` 9.5, 같은 종류끼리 `sameSpacing` 20) → 숲 가장자리 `edgeCount` 26 → 길가 `roadsideCount` 12 → 낱개 풀 `tuftCount` 30·낙엽 `leafCount` 36·돌 `stoneCount` 14. 놓은 것끼리는 그림의 보이는 부분 기준으로 겹치지 않게 하고(둥근 풀은 타원, 거리 `plantRoom` 1.12), 나무·울타리·텐트·길·꽃 타일 자리는 피함. 씬에 칸 맞춰 칠한 꽃 타일(`plantTileName` TilePlant)은 실행 중에만 `plantTileJitter` 0.38칸까지 흩뜨림. 같은 시드 = 같은 배치. 최대 `maxObjects` 600개(평균 약 547개). `tree` 목록은 비어 있어 나무는 씬에 있는 것만 씀(지워진 그림 칸은 건너뜀).
- 식생 배치 영역: `MapDecorGenerator.FindArea`가 두께 3 초과 또는 맵 절반 미만 길이의 벽은 가장자리에서 빼고 배치 금지 영역(`interiorWalls`)으로 처리.
- 앞뒤 정렬 `DecorDepthSort`(`MapDecorConfig.depthSort`): 높이 `standMinHeight` 0.8 이상 식생은 몬스터의 발이 식생 밑동보다 위(뒤)에 있고 겹칠 때만 몬스터 앞에 그림. 나무는 일반 몬스터보다 항상 앞, 중간보스·보스는 뒤에 있을 때만 가려짐. 밑동 위치 `standBaseRate` 0.25, 씬 나무 `sceneTreeBasePad` 0.4. 플레이어는 가리지 않음.
- 설치 도구 범위 표시(`TimedDevice`, 폭탄 통·마비 두꺼비): 옅은 바탕 + 남은 시간에 따라 커지는 안쪽 원 + 도는 점선 + 바깥 테두리(테두리 바깥쪽 = 실제 반경). 그림은 `RangeCircleSprite`가 만들고 수치는 `RunConfig` range*.
- 이펙트: 보호막·냉기 발자국 = Shield&ice_effact, 연쇄 번개 = lightning_effect. 슈퍼 그물망 아이콘 `Object_Net_Red.png`.
- 1206 아이템·전투: 슈퍼 그물망은 Q 슬롯에 보관 후 사용(RunConfig.superNetStorable, 보관 중엔 선택지 제외). 비드론 48마리(틈 없는 원)·시작 반경 9·축소 속도 0.275, 소환 이펙트 동안 원 중심이 플레이어를 따라가다 등장 0.15초 전 고정(waspFollowBeforeSpawn·waspSpawnLockTime). 슈퍼 그물망 설명 「사용 시 10초간 경험치 획득 범위가 크게 증가합니다」. 휘청휘청 시작 무기 나무막대기. 대검 R 모아 베기 돌진 중 무적(회전 시간 + chargeDashInvincibleExtra 0.1초).
- 케스킹 돌진 중 달리기 그림 4장 x`chargeRunAnimMul` 3.5 + 발밑 먼지(`chargeRunFrames`).

### 테스트 모드 (TestMode.cs)
- 클릭: 패널 자리에 투명한 막(`blockerOrder` 30000)을 깔아 뒤에 있는 게임 버튼(ESC 설정 창의 탭 등)이 함께 눌리지 않게 함.
- 모양: Object_Panel 양피지·버튼 바(`BuildSkin`), 위쪽 갈래 6개("소리" = 효과음 듣기, 나머지는 다음과 같음) — 성장(레벨업·기믹·코인·아침 선택지·젬) / 낮·밤(낮밤·대장·기지·군락·포탑·캠프 처벌·맵 시드) / 전투(무적·체력·메인 보스·중간보스·보물상자 떨어뜨리기) / 무기(메인무기·레벨·각성·스킬 쿨타임) / 능력치. 켜진 항목은 초록, 초기화·제거류는 빨강. 크기는 `panelScale`·`panelFontSize`·`panelHeightRate`.
- 낮/밤
  - '낮/밤 넘기기': 지금 단계를 바로 끝냄
  - '밤 즉시 시작': 귀환 준비부터 바로 시작
  - '낮 즉시 종료': 귀환 준비로 넘김(군락 미처치 페널티 확인용)
- 밤 웨이브·대장·보스
  - '기지 체력 -10': 기지 체력을 10 깎음
  - '대장 몬스터 즉시 소환 (밤)': 밤에 대장을 바로 소환
  - '보스 즉시 소환': 메인 보스를 바로 소환
  - '보스 체력 50%로 (광폭화 보기)': 2페이즈 진입·광폭화 연출 확인용
  - '보스 숨고르기 시작': 지금 패턴이 끝나면(간격 대기 중이면 바로) 숨고르기 시작
  - '보스 패턴 지정 실행': 등록된 패턴 목록에서 골라 1회 실행(사이클 위치는 그대로). 사이클이 간격 대기 중이면 바로, 패턴·숨고르기 중이면 끝난 직후 실행해 패턴이 겹치지 않음(`BossPattern.RunningCount`로 확인)
- 몬스터 (전투 갈래, 배율 `fastScale` 5)
  - '몬스터 스폰 5배': 낮은 스폰 속도, 밤은 한 번에 나오는 수(늘어난 만큼은 웨이브 수에 세지 않음)
  - '몬스터 이동속도 5배 (일반 몬스터)': 낮·밤 일반 몬스터와 밤 대장. 중간보스·메인 보스는 그대로
- 군락
  - '군락 즉시 생성': 현재 일차 기준으로 군락 생성
  - '군락 파괴': 모든 둥지 파괴(보상 확인)
  - '[임시] 군락 생성 제외 구역 표시' (1장 임시 항목)
- 포탑
  - '포탑 전체 건설': 코인 없이 발판 5곳 모두 건설
  - '포탑 초기화': 포탑을 지우고 발판 타일 복구
  - '포탑 사거리 원 표시 (임시)' (1장 임시 항목)
- 레벨업·기믹
  - '레벨업 발동': 레벨업 창을 바로 엶
  - '이 레벨로 레벨업': 입력한 레벨의 선택 규칙(17의 배수·5의 배수·짝수·홀수)으로 레벨업
  - '전투 기믹 카드 올리기': 기믹 카드를 골라 1단계씩 올림
  - '시간 정지 즉시 발동': 지금 단계의 시간만큼 정지(카드가 없으면 완성 시간 8초)
  - '전투 기믹 카드 초기화': 가진 기믹 카드를 모두 0단계로 되돌리고 진행 중 효과를 지움
  - '리롤 횟수 무한', '레벨업 불가 (경험치로 레벨업 안 함)' 토글
- 메인무기·시너지
  - '메인무기로 얻기' 5종: 그 무기를 바로 메인무기로
  - '무기 레벨 +1' 5종: 보조무기 레벨 +1(메인무기 제외, 시너지 공명·각성 확인용)
  - '각성 효과 즉시 발동': 지금 메인무기의 각성 효과를 조건과 관계없이 발동
  - '전용 스킬 쿨타임 없음' 토글
- 능력치
  - '세부 능력치 더하기': 능력치마다 [+]/[-] (상점 출처로 들어가고, [-]는 감소 항목으로 따로 곱)
  - '최종 능력치 확인 (출처별)' 토글
  - 공격력·쿨타임 감소·스테미나·이동속도 막대: 전체 능력치를 막대 값이 되도록 보정
  - '능력치 원래대로': 막대 보정 해제
- 젬
  - '젬 +5 지급', '젬 +16 (전종)', 클리어 횟수 0/1/2, '저장 초기화'
  - '특수 젬 +1 생성', '조각 +50'
- 소리 (`SfxGuide`: 새 효과음을 넣으면 여기에도 한 줄 추가)
  - 효과음마다 '언제 나는지 <파일 이름>' 버튼. 누르면 게임과 같은 크기로 재생, 여러 개면 누를 때마다 다음 것
  - '방금 난 소리': 게임 중 난 효과음을 새것부터 `recentSounds` 6줄 표시
- 캠프 처벌
  - '캠프 처벌 +10초': 처벌 전에는 누적 +10초, 처벌 중에는 게이지 +10
  - '버틴 시간 +10초': 처벌 중 스택 +1
  - '가진 모든 무기 초기화': 메인·보조 무기를 전부 빼고 무기 레벨 0·시너지 초기화, 시작 나무 막대기만 남김
  - '캠프 처벌 확인창 열기/닫기' (1장 임시 항목)
- 아침 선택지
  - '아침 선택지 열기'
  - '아침 카드 골라서 제시': 고른 카드를 그 등급 자리에 강제 제시(`MorningChoice.ForcedId`)
- 기타
  - '체력 회복', '코인 +100', '피격 판정 OFF (무적)' 토글
  - '내 체력 99999' 토글(켤 때 가득 참, 끄면 원래 최대 체력), '보스 체력 99999로' 버튼 (피해량 측정용, 값 `testHealth`)
  - 중간보스 단계 강제 시작(종별 버튼)
  - 맵 시드: '이 시드로 생성', '새 시드'

### 유니티 버전·그리기
- Unity 6000.7.0f1 (URP 17.7.0, Cinemachine 6.7.0, Input System 6.7.0, uGUI 2.7.0, Recorder 5.1.8). 2022.3으로 되돌려 열면 안 된다(씬·설정이 유니티 6 형식으로 저장됨).
- 그림 재질: 플레이어·그림자·메인무기 프리팹은 URP `Sprite-Unlit-Default`. 코드로 만드는 이펙트·화살·동전은 플레이어 재질을 따라 쓴다(`playerSprite.sharedMaterial`). 유니티 내장 `Sprites-Default` 재질은 SpriteRenderer에 쓰지 않는다(앞 그림의 텍스처가 뒤 그림으로 새어 나가 흰 판·엉뚱한 그림으로 보임).
- 직접 만드는 스프라이트 셰이더는 `HitSprite.shader`처럼 URP `Core2D.hlsl` + 재질 값을 `CBUFFER UnityPerMaterial` 안에 둔다. 예전 방식(`CGPROGRAM` + `UnityCG.cginc`)은 위와 같은 문제가 생긴다.
- 대검 저스트 후광 = `HitSprite.mat` 복사본에 `_Solid` 1 (그림 모양 단색).
- 피해 숫자(`GameManager.damageNumber`): 나눔스퀘어라운드 EB, 획 굵기 `faceDilate` 0.2, 맨 위 층(`sortingLayer` JOY STICK)이라 캐릭터·먼지에 가려지지 않음. 보스처럼 큰 대상은 몸 가운데에서 `maxRise` 2.2까지만 올리고, 화면 위쪽 끝에서 `screenPad` 1.6 안쪽에 둠.
- 피해 숫자 등 TextMesh Pro 셰이더는 `Assets/TextMesh Pro`의 것을 쓴다. uGUI 버전을 올리면 TMP Essential Resources를 다시 가져와야 글자가 네모로 깨지지 않는다.

## 4. 설계 결정과 이유
- 보스는 텐트 울타리를 통과한다. CampZone이 보스와 벽의 충돌을 끄고 밀어내지 않으며, 보스는 우회하지 않는다. 보스 돌진은 원래 방식(예고가 끝날 때 플레이어 쪽으로)이다.
- 중간보스 케스킹 돌진: 울타리에 가려 있으면 돌아 들어가며 기다리고, 오래 가려져 있으면 모서리로 질러간다. 모서리 돌진 뒤에는 쿨타임 없이 짧은 예고로 바로 이어서 돌진한다. 예고 중 울타리 뒤로 숨으면 벽을 타고 들이받는다. 예고 화살표는 실제 돌진 범위(몸 앞부분 기준)에 맞춰 그린다. `chargeDistance`는 11이다.
- 울타리 그림은 씬에 직접 배치한다. 출입 금지 영역은 그 배치에 자동으로 맞춘다(`fitAreaToFence`). 앞뒤 정렬은 FenceDepthSort가 맡는다.
- 일반 몬스터와 중간보스는 `CampZone.SlideAround`로 울타리 벽을 따라 미끄러진다(몸 반지름 + `campSlidePadding`). 벽을 정면으로 밀면 가까운 모서리 쪽으로 돌아 나간다. 벽 충돌체에 몸을 밀어 넣거나, 모서리에서 가장 가까운 변으로 되밀려 제자리에 끼는 문제를 막기 위해서다.
- 문 애니메이션은 문틀 그림이 프레임마다 조금씩 달라 꿈틀거려 보인다. 그래서 중간 프레임 하나만 쓴다(열림: Open_2 → Open_4, 닫힘: Close_2 → Close_4, 12fps).
- 캠프 처벌이 해제되면 강화된 몬스터의 추가 체력과 붉은 색이 서서히 원래대로 돌아간다. 처벌 뒤 못 잡는 몬스터 때문에 레벨업이 막히는 악순환을 막기 위해서다.
- 캐릭터 그림은 모든 프레임에 같은 배율을 쓰고 발(그림 아래)을 같은 자리에 맞춘다. Stand 애니메이션 중 한 프레임만 위로 5px 길어서, 칸 맞춤(preserveAspect)이나 가운데 맞춤이면 몸이 눌리거나 발이 들썩인다.
- 능력치 종류는 따로 StatType을 만들지 않고 기존 `RunStat`에 추가한다.
- 보호막·냉기 이펙트는 시트 프레임마다 그림 위치가 달라 넘기면 좌우로 꿀렁거려서 한 장만 쓰고 투명도로 숨쉬게 했다. 냉기는 몬스터 바로 뒤에 그리고 몸을 푸르스름하게 칠한다(풀리면 원래 색).
- 보석 전문가 대기는 한 그림에 멈춘 채 숨쉬기만 한다(크기 변화는 픽셀이 꾸물거려 쓰지 않고, 3.2초에 2px를 정수 픽셀로 위아래). 대기 그림 6장을 계속 돌리면 포즈 차이 때문에 뚝뚝 끊겨 보여서 바꿨다.
- 메인무기 기본값에 5레벨까지의 성장과 공격속도 상한을 녹였다. 쌍검·대검은 성장이 상한에 잘려 상점 공격속도가 효과 없었는데, 새 기본값 기준이라 빨라진다.
- 낮 몬스터 일반 개체는 풀 오브젝트라(밤 웨이브가 다시 꺼내 씀) 상태를 기록해 두었다가 풀에서 새로 꺼내 되살린다.
- 밤 웨이브 몬스터는 경로로 강제 이동(MovePosition)이라 플레이어를 밀었다. 그래서 물리 충돌을 끄고 겹침으로 접촉 피해를 준다.
- 밤 웨이브 몬스터는 재배치(`RePostion`)에서 뺀다. 재배치가 밤 몬스터를 한 물리 프레임 동안 맵 밖으로 옮겨 포탑이 빈 곳을 조준·발사했기 때문이다.
- 대장 그리기 순서를 3으로 둔다. 일반 몬스터 2와 같으면 겹칠 때 번갈아 그려져 깜빡이기 때문이다.
- 히트스톱은 timeScale 0이 아닌 0.02를 쓴다. 0이면 레벨업·일시정지와 구분할 수 없고, 0일 때 숨는 표시(군락·중간보스·밤 웨이브)가 깜빡인다.
- 대장은 맞아도 멈추지 않는다(`bossIgnoreHitStall`). 피격 애니메이션 정지와 일시정지 뒤 일정 재설정 때문에 새벽까지 못 오던 문제를 막기 위해서다.
- 체력바는 플레이어 자식 월드 캔버스로 옮긴다. PixelPerfectCamera가 그릴 때 정사영 크기를 바꾸고 Follow가 FixedUpdate에서 위치를 계산해, 화면 캔버스 방식은 순서를 바꿔도 떨림이 남았기 때문이다.
- 헤비보우건 탄창 게이지는 체력바 아래 끝을 매 프레임 따라간다. 고정 위치(`gaugeOffsetY`)가 화면 비율 변경 뒤 체력바와 겹쳐 가려졌기 때문이다.
- 중간보스 Rigidbody2D 보간은 첫 FixedUpdate 뒤에 켠다. 보간이 원점에서 시작해 첫 프레임에 화면 안에 보였기 때문이다.
- 둥지 그림은 첫 프레임에 고정한다. 시트 칸 위치가 프레임마다 달라 꿈틀거렸기 때문이다.
- 큰 글씨는 불투명 8방향 외곽선(`SoftOutline`)을 쓴다. 기본 Outline은 대각선 4방향만이라 두껍게 하면 모서리가 뾰족했고, 반투명 한 겹을 두껍게 주면 부드러운 글꼴에서 번져 보였기 때문이다.
- 감속(냉기·끈적이)은 곱하지 않고 가장 강한 하나만 쓴다.
