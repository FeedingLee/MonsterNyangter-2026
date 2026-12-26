# 효과음 목록

- 이름 칸은 `Assets/Resources/SfxCatalog.asset`에서 클립·볼륨·높이 범위를 바꿈. 나머지는 적힌 에셋이나 씬에서 바꿈.
- 게임 안에서는 테스트 모드 '소리' 갈래에서 언제 나는지 보며 들을 수 있음.
- 임시음 연결은 없음. 2026-12-26 초벌 교체(사용자 확인 전)는 임시음 여부 칸에 '초벌'로 표시.
- 3절 소리의 크기는 `SfxCatalog.clipGains`(파일별 크기 보정, 없으면 1)와 `GimmickCatalog`의 ~Volume 값에서 바꿈.
- 고를 수 있는 파일은 `Assets/Audio/SFX`와 `Assets/Assets Folder/8bit SFX`. 소리 파일은 모두 저장소에 올리지 않음.
- '비움 → 이름'은 칸이 비어 있으면 그 이름 칸의 소리가 난다는 뜻.

## 1. 이름 칸: 행동 피드백 (10개)

| 슬롯 이름 | 사용 위치 | 원하는 느낌 | 현재 연결 파일 | 볼륨 | 임시음 여부 |
|---|---|---|---|---|---|
| Chest_Appear | 보물상자가 떨어져 바닥에 닿을 때 | 낮고 짧은 쇠 소리 '툭' | Custom/Chest_Land (metalPot1을 낮추고 짧게 자름) | 0.58 | 사용자 요청으로 바꿈 |
| Chest_Open | 보물상자 뚜껑이 열릴 때 | 기대감 있는 상승음 + 반짝임 | achievement | 0.61 | 초벌 |
| Card_Hover | 아침 카드에 마우스를 올릴 때 | 아주 짧은 톡 | hover-1 | 0.45 | 초벌 |
| Card_Confirm | 아침 카드를 고를 때 | 기분 좋은 확정음 | confirm-2 | 0.37 | 초벌 |
| Shop_Fail | 상점에서 코인이 모자랄 때 | 낮은 '부-붑' | error-2 | 0.85 | 초벌 |
| Build_Tick | 포탑 건설 게이지가 차는 동안 | 나무를 한 번 두드림 | chop | 0.29 | 초벌 |
| Base_Hit | 기지 피격 | 둔탁한 충격 | impact_punch_medium_002 / 003 / 004 (무작위) | 0.77 | 초벌 |
| Base_LowHp | 기지 체력 30% 이하 (한 판 1회) | 다급한 경고음 | warning | 0.62 | 초벌 |
| Night_Start | 밤 시작 | 밤이 내리며 부는 낮은 바람 | Wind Spell Impact 3 | 0.34 | 초벌 |
| Morning_Start | 아침 시작 | 밝은 전환음 | notify-chime | 0.39 | 초벌 |

### 소리가 없던 순간 (10개, 2026-12-26 추가)

| 슬롯 이름 | 사용 위치 | 원하는 느낌 | 현재 연결 파일 | 볼륨 | 임시음 여부 |
|---|---|---|---|---|---|
| Shield_Break | 보호막이 피해를 막고 깨질 때 | 유리 깨짐 | BreakGlass_03 | 0.65 | 초벌 |
| Chain_Lightning | 연쇄 번개가 나갈 때 | 짧은 전기 | ElectroZap (높이 0.95~1.1) | 0.39 | 초벌 |
| Launch_Land | 날려 보낸 몬스터가 땅에 떨어질 때 | 털썩 | dropLeather (높이 0.9~1.1) | 0.65 | 초벌 |
| Nest_Hit | 군락을 때릴 때 | 나무 둥지를 치는 소리 | wood_03 (높이 0.9~1.15) | 0.5 | 초벌 |
| Quest_Success | 의뢰 성공 알림 (0.7초 늦게) | 밝은 멜로디 | success-2 | 0.44 | 초벌 |
| Quest_Fail | 의뢰 실패 알림 (0.7초 늦게) | 처지는 멜로디 | error-3 | 0.71 | 초벌 |
| Base_Fall | 기지가 무너질 때 | 땅이 무너짐 | Earth Spell Impact 3 | 0.37 | 초벌 |
| Mini_Appear | 중간보스 등장 문구 | 땅이 낮게 울림 | Earth Spell Impact 5 | 0.36 | 사용자 요청으로 바꿈 |
| Big_Dead | 중간보스·밤 대장이 쓰러질 때 (처치음에 더함) | 큰 몸이 쿵 | impact_punch_heavy_001 / 003 (높이 0.85~0.95) | 0.89 | 초벌 |
| Camp_Withdraw | 최종 보스 전에 캠프가 사라질 때 | 휩쓸고 가는 바람 | Wind Spell Impact 1 | 0.36 | 초벌 |

## 2. 이름 칸: 기존 효과음 (20개, 볼륨은 `SfxCatalog.asset`에서 확인)

| 슬롯 이름 | 사용 위치 | 원하는 느낌 | 현재 연결 파일 ([MHS], x2 = 두 배로 자주) | 임시음 여부 |
|---|---|---|---|---|
| Enemy_Dead | 몬스터·중간보스 처치 | 짧게 터지는 소리 | Monster_Dead_1 x2, Monster_Dead_2 | 아님 |
| Enemy_Hit | 몬스터·중간보스 피격 (높이 0.9~1.3 무작위) | 가벼운 타격 | Monster_Hit_1 x2, Monster_Hit_2 | 아님 |
| Player_LevelUp | 레벨업 창, 시너지·완성 팝업, 업적 알림 | 밝은 상승음 | LevelUp | 아님 |
| Weapon_Melee | 쌍검·랜스 공격, 칼날 폭풍 | 날카로운 베기 | Enemy_hit_1, Enemy_hit_2 x2 | 아님 |
| Select | 버튼·클릭 | 낮고 잔잔한 톡 | Custom/Click_Low (click-soft-1을 한 옥타브 낮춤) | 사용자 요청으로 바꿈 |
| Weapon_Range | 활·보우건 발사 | 가벼운 발사 | Range_1, Range_2 x2 | 아님 |
| NyanEaster | 이스터에그 | 장난스러운 소리 | Beep~ | 아님 |
| Weapon_Sniper | 저격, 대검 저스트 성공, 관통 섬광 | 묵직한 발사 | Sniper_1 x2, Sniper_2 | 아님 |
| Weapon_GreatSword | 대검 내려찍기·후리기·회전, 랜스 꽂힘 | 무거운 휘두르기 | GreatSword_1 x2, GreatSword_2 | 아님 |
| Weapon_ChargeMod | 메인무기 스킬 발동, 보우건 모드 전환 | 기운이 차는 소리 | Lance_ChargeMod_2 | 아님 |
| Anj_FireShoot | 보스 불꽃·레이저·불길 | 불 뿜기 | Anj_FireShoot_2 | 아님 |
| Anj_Rock | 보스 돌 던지기 | 바위 부서짐 | Anj_Rock | 아님 |
| Anj_Blade | 보스 칼날 | 날카로운 바람 | Anj_Blade_4 | 아님 |
| Anj_DashYelling | 보스 돌진 예고·포효 | 포효 | Anj_DashYelling | 아님 |
| Anj_Dash | 보스 돌진 | 땅을 울리는 질주 | Anj_Dash | 아님 |
| Anj_Landing | 보스 착지·찍기 | 묵직한 착지 | Anj_Landing | 아님 |
| Anj_Dead | 보스 쓰러짐 | 쓰러지는 울음 | Anj_Dead_2 | 아님 |
| Anj_Jump | 보스 점프 | 도약 | Anj_Jump_3 | 아님 |
| Exe_Get | 경험치 획득 (이어서 주울수록 도레미로 높아짐) | 가볍게 톡 | EXP_GET_4 | 사용자 요청으로 바꿈 |
| Player_hit | 플레이어 피격 | 둔탁한 타격 | Player_Hit | 아님 |

## 3. 설정 에셋·씬에 따로 연결된 효과음

| 슬롯 이름 | 사용 위치 | 원하는 느낌 | 현재 연결 파일 | 임시음 여부 |
|---|---|---|---|---|
| RunConfig.returnPrepSound | 귀환 준비 시작 | 경고음 | [MHS] Ready for night | 아님 |
| RunConfig.bossUnitSound | 밤 대장 등장 | 위압적인 등장음 | [MHS] King_wave Sound | 아님 |
| RunConfig.colonyBreakSound | 군락 파괴 | 무너지는 소리 | Earth Spell Impact 4 | 초벌 |
| RunConfig.colonyWarningSound | 군락 미처치 경고 | 경고음 | [MHS] Warning | 아님 |
| RunConfig.colonyAppearSound | 군락 등장 | (소리 없음으로 정함) | 비움 | - |
| RunConfig.penaltySound | 캠프 비비기 처벌 | 불길한 괴물 울음 | creature_roar_03 | 초벌 |
| RunConfig.coinSound | 코인 획득 (경험치와 이어서 함께 높아짐) | 맑고 짧은 '띵' | text-blip-mid | 사용자 요청으로 바꿈 |
| RunConfig.shopOpenSound | 상점 열기 | 배낭 끈을 푸는 소리 | clothBelt | 초벌 |
| RunConfig.shopBuySound | 상점 구매 | 동전 소리 | coins | 초벌 |
| RunConfig.shopClickSound | 상점 카드 고르기·나가기 | 잔잔한 딸깍 | click-wood-1 | 초벌 |
| RunConfig.coinPouchSound | 코인 주머니 | 주머니 속 동전 | handleCoins | 초벌 |
| RunConfig.placeSound | 폭탄 통·마비 두꺼비 설치 | 톡 놓는 소리 | bookPlace1 | 초벌 |
| RunConfig.uiPickSound | UI 클릭 | - | 비움 → Select | 아님 |
| RunConfig.skillActivateSound | 메인무기 스킬 발동 | - | 비움 → Weapon_ChargeMod | 아님 |
| RunConfig.bombSound | 폭탄 통·처치 폭발 | 폭발 | explosion_crunch_000 | 초벌 |
| RunConfig.toadSound | 마비 두꺼비 | 전기 충격 | HeavyZap | 초벌 |
| RunConfig.foodSound | 음식 섭취 | 아삭아삭 꿀꺽 | Custom/Eat_Crunch (직접 만든 소리) | 사용자 요청으로 바꿈 |
| RunConfig.dodgeSound | 회피 | 휘익 | sword_move_6 | 아님 |
| TurretConfig 석궁·끈적이·발리스타·화룡포 fireSound | 포탑 발사 | 종류별 발사음 | [MHS] Range_1 / creature_slime_03 / [MHS] Sniper_2 / spell_fire_02_loud | 끈적이·화룡포 초벌 |
| TurretConfig.buildSound | 포탑 완성 | 기분 좋은 완성음 | success-1 | 초벌 |
| TurretConfig.explodeSound | 포탑 폭발탄 | 짧은 폭발 | BlastImpact_02 | 초벌 |
| GimmickCatalog.rewindSfx | 되감기 시작 | 테이프 되감기 | [MHS] Rewind | 아님 |
| GimmickCatalog.rewindEndSfx | 되감기 도착 | 도착음 | [MHS] Rewind_End | 아님 |
| GimmickCatalog.timeStopSfx | 시간 정지 시작 | 낮고 부드러운 '우웅' | EMP_01 | 사용자 요청으로 바꿈 |
| GimmickCatalog.timeStopEndSfx | 시간 정지 해제 | 솟아오르며 풀리는 소리 | Retro Charge Magic 11 | 초벌 |
| GimmickCatalog.thunderSound | 연쇄 번개 완성의 벼락 | 전기 폭발 | ElectricExplosion | 초벌 |
| MenuCatalog.clickSound | 타이틀 메뉴·설정 창 클릭 | 낮고 잔잔한 톡 | Custom/Click_Low | 사용자 요청으로 바꿈 |
| WeaponSynergyData.popupSound | 시너지·완성 팝업 | - | 비움 → Player_LevelUp | 아님 |
| WeaponSynergyData.cleaveSound / beamSound / bladeStormSound | 각성 효과 | - | 비움 → Weapon_GreatSword / Weapon_Sniper / Weapon_Melee | 아님 |
| WeaponSynergyData.flashDashSound | 쌍검 돌진·섬광 | - | 비움 → Weapon_ChargeMod / Weapon_Sniper | 아님 |
| Main.unity 리롤 sound | 레벨업 리롤 | 카드 섞기 | [MHS] Reroll | 아님 |
| Main.unity 필살기 useSound 4종 | 필살기 사용 | 무기별 큰 효과음 | [MHS] EXP_GET_2 / Gajabu_ult / BowaBowa_ult / Wiggler_ult | 아님 |
| Main.unity healSound | 꿀벌레 회복 | 회복음 | [MHS] EXP_GET | 아님 |
| Main.unity sniperShotSound | 정밀 저격 발사 | 묵직한 총성 | [MHS]HeavyBow_R_Shoot | 아님 |
| Main.unity shellDropSound | 탄피 떨어짐 | 금속 떨어짐 | [MHS]HeavyBow_R_Reload | 아님 |

- Main.unity 메인무기 설정의 나머지 칸(백대쉬·부채꼴·화살비·모드 전환·조준·연사·내려찍기·후리기·저스트·던지기·파장 등)은 비어 있고, 이름 칸의 소리를 대신 내거나(발사·베기·스킬 계열) 소리가 없음(충전 완료·조준 시작/종료·끌기 등).
