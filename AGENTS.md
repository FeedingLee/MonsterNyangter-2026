# 몬스터 냥터 (MonNyang) — Codex 작업 규칙

Unity 2022.3 2D 프로젝트. 스크립트는 `Assets/Script/Main`, 에디터 전용은 `Assets/Script/Editor`.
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

## 확인 (Unity MCP)
- 스크립트를 고친 뒤 새로고침·컴파일 → 콘솔 오류 0개 → 새 타입·멤버가 실제로 반영됐는지 확인한 뒤 측정한다.
- 플레이 확인: TestMode를 켜고(`FindObjectOfType<TestMode>(true)` → 활성화, `noHit`·`noLevelUp`) `GameManager.instance.GameStart(0)`. 측정값마다 `isLive`·`timeScale`·`Time.time`을 함께 적는다.
- 끝나면 플레이 모드를 끈다.

## 보고 (마지막 답변, 짧게)
- 단계별 통과/실패
- 바꾼 파일 목록과 요약 3줄 이내
- 측정값 표 (isLive·timeScale·Time.time 포함)
- 작업서와 다르게 한 점, 못 한 점
- 이번 작업에 쓴 토큰 수(알 수 있으면)
