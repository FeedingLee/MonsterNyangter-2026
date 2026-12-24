# 몬스터 냥터 (MonNyang) — Codex 작업 규칙

Unity 6000.7 (Unity 6.7) 2D 프로젝트. 스크립트는 `Assets/Script/Main`, 에디터 전용은 `Assets/Script/Editor`.
Claude가 작업서(`Recordings/*_task.md`)로 구현을 맡긴다. 작업서와 이 파일이 다르면 작업서를 따른다.

## 시작 전
- `Docs/HANDOFF.md`(현재 상태)를 읽는다. `Library`, `Temp`, `Logs`는 읽지 않고, `.unity` 씬 파일은 통째로 읽지 않는다(grep만).

## 코드 작성 (CLAUDE.md '코드 작성'과 같음)
- 수치는 전부 인스펙터에서 조정 가능하게 노출한다 (주로 `RunConfig` 직렬화 필드). 새 수치마다 한국어 주석.
- 변경 부분만 수정한다. 파일을 통째로 다시 쓰지 않는다.
- 스크립트는 UTF-8 BOM + CRLF를 유지한다. 새 파일도 같은 형식.
- 주석과 UI 문구는 한국어. UI는 게임 에셋(Object_Panel 양피지·바 스프라이트 등)을 쓴다.
- 지정한 것 외의 무적 시간 추가, 보스 패턴 무효화 금지. 보스 1회 피해 160 이하, 보스 피해 상한(MaxDamage) 코드는 수정하지 않는다.
- 씬 파일은 작업서에 없으면 수정하지 않는다(실행 중 처리 우선). 플레이를 끝낼 때 씬을 저장하지 않는다.
- git 명령(commit, reset, checkout, stash)은 쓰지 않는다. 변경은 작업 트리에 그대로 둔다.

## 함정 점검 (지난 하청에서 실제로 나온 것)
- 게임이 멈춘 동안(timeScale 0: 레벨업 창, ESC) 연출·타이머가 진행되면 안 된다. `Time.unscaledDeltaTime` 금지, 게임 시간 기준.
- 다시하기(새 판)는 씬을 다시 불러온다. static 값이 남아 두 번째 판에서 동작이 달라지지 않게 한다.
- `FindObjectsOfType` 등으로 대상을 찾을 때 이름·부모·컴포넌트로 좁힌다. 투사체·이펙트·나뭇잎·구름 그림자·풀 오브젝트가 섞이지 않게.
- 컴파일만 하고 끝내지 않는다. 작업서 '확인할 숫자'를 플레이로 전부 측정하고, 못 한 항목은 이유를 적는다 (1208_보스_1에서 측정 0건으로 끝나 되돌려 보냄).
- 간격·시간 측정은 다른 대기가 섞이지 않게 한다. 예: 보스 패턴 간격은 즉시 끝나는 패턴만 남기거나(`patterns` 리스트를 실행 중에만 줄이기) 로그 시각 차이에서 패턴 길이를 뺀다 (돌진 뒤 3초 대기가 섞여 5.98초를 '실패'로 보고한 적 있음).
- MCP 호출 1회에 몇 초 걸리므로, 짧은 구간(수 초 안)에 개입해야 하는 측정은 실행 중에만 시간을 늘려(파일 저장 없이) 잰다.
- 한국어 주석이 깨지지 않게 새 파일은 UTF-8 BOM으로 쓰고, 쓴 뒤 다시 읽어 확인한다.
- 프리팹·씬 YAML을 손으로 고치지 않는다. 컴포넌트 추가·참조 연결은 Unity MCP(execute_code의 PrefabUtility.LoadPrefabContents → SaveAsPrefabAsset)로 한다 (1208_보스_2에서 손편집한 컴포넌트가 m_Component에 안 들어가 붙지 않았고 BOM·CRLF로 바뀜). 새 스크립트 .meta도 직접 만들지 말고 새로고침으로 생성.
- 새 .cs 파일을 만든 뒤 "타입을 찾을 수 없음" 오류는 새로고침(refresh_unity force + compile, scope all) 후 다시 확인한다. 거기서 멈추지 않는다.
- 컴파일 오류가 남은 채로 끝내지 않는다. 오류를 고칠 때까지 진행하고, 끝까지 못 고치면 '미완료'로 보고한다 (1208_보스_2에서 컴파일 실패로 끝남).
- execute_code(codedom, C# 6): `Object`는 `UnityEngine.Object`로 쓴다(모호). 플레이 모드 진입 직후 첫 호출은 빈 결과로 실패할 수 있으니 1회 다시 부른다. `GameRetry()`와 같은 호출 안에서 `GameStart`·소환을 하지 않는다(씬은 다음 프레임에 다시 불러옴).
- 플레이어 피해량을 잴 때는 플레이어를 보스에서 떼어 둔다. 보스 몸에 닿아 있으면 접촉 피해(초당 50)가 섞인다.
- 레거시 `Input.GetKeyDown`은 코드로 흉내 낼 수 없다. 키 입력이 필요한 측정은 입력 대체 지점(예: `BossRoarPattern.KeyDownSource`)을 쓰고, 없으면 보고한다.
- Unity 코루틴 안에서 `yield return StartCoroutine(...)`으로 부른 하위 코루틴은 바깥 코루틴을 `StopCoroutine`해도 계속 돈다. 패턴 중단·정리는 상태값(`isBossLive` 등) 검사나 `ClearAll`류로 한다.

## 확인 (Unity MCP)
- 완료 = 작업서 '확인할 숫자'를 전부 측정한 상태다. 컴파일 통과만으로 끝내지 않는다.
- 스크립트를 고친 뒤 새로고침·컴파일 → 콘솔 오류 0개 → 새 타입·멤버가 실제로 반영됐는지 확인한 뒤 측정한다.
- 플레이 확인: TestMode를 켜고(`UnityEngine.Object.FindObjectOfType<TestMode>(true)` → 활성화, `noHit`·`noLevelUp`) `GameManager.instance.GameStart(0)`. 측정값마다 `isLive`·`timeScale`·`Time.time`을 함께 적는다.
- 일괄 측정 (기본 방법): MCP 호출 사이 간격이 몇 초라 호출로 프레임 단위를 잴 수 없다. 측정 항목을 임시 측정 스크립트 하나로 묶는다.
  1. 플레이 전에 `Assets/Script/Main/ZzMeasure_작업명.cs`(MonoBehaviour)를 만든다. `IEnumerator Run()` 안에서 항목을 차례로 실행·측정하고, 결과를 `public static string Report`에 줄 단위로 쌓고, 끝나면 `public static bool Done = true`.
  2. 새로고침·컴파일 → 플레이 → execute_code로 게임 시작·상황 준비 후 `new GameObject().AddComponent<ZzMeasure_…>()`에서 `StartCoroutine(m.Run())`.
  3. execute_code로 `Report`를 몇 번 읽어 `Done`까지 기다린다.
  4. 플레이를 끄고 측정 스크립트와 .meta를 지운 뒤 새로고침해 콘솔 오류 0을 확인한다.
  - 대기는 게임 시간(`Time.deltaTime` 누적)으로, 일시정지 확인은 `GameManager.instance.Stop()`/`Resume()` + `WaitForSecondsRealtime`으로 한다.
  - 특정 순간을 잡아야 하면 `Application.onBeforeRender += () => {...}` 콜백으로 프레임마다 검사하고 `AppDomain.CurrentDomain.SetData`에 결과를 남긴다.
  - 실행 중 패턴 목록·수치를 바꿔야 하면 측정 스크립트 안에서 바꾸고 끝에 되돌린다(파일 저장 없음).
- 끝나면 플레이 모드를 끈다.

## 보고 (마지막 답변, 짧게)
- 단계별 통과/실패
- 바꾼 파일 목록과 요약 3줄 이내
- 측정값 표 (isLive·timeScale·Time.time 포함)
- 작업서와 다르게 한 점, 못 한 점
- 이번 작업에 쓴 토큰 수(알 수 있으면)
