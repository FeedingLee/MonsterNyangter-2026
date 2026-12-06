# 몬스터 냥터 (MonNyang) 작업 규칙

Unity 2022.3 2D 프로젝트. 스크립트는 `Assets/Script/Main`, 에디터 전용은 `Assets/Script/Editor`.

## 작업 시작 전
- Docs/HANDOFF.md(현재 상태)를 먼저 읽는다. 지난 경위가 필요할 때만 Docs/CHANGELOG.md를 grep으로 찾아 읽는다.

## 읽기 범위
- `Library`, `Temp`, `Logs` 폴더는 읽지 않는다.
- `.unity` 씬 파일은 통째로 읽지 않는다 (grep과 한 줄 단위 수정만).
- 경로를 모르면 grep으로 찾는다.

## 코드 작성
- 수치는 전부 인스펙터에서 조정 가능하게 노출한다 (ScriptableObject 또는 직렬화 필드).
- 전체 코드를 다시 출력하지 않고 변경 부분만 수정한다.
- 스크립트는 UTF-8 BOM + CRLF로 저장한다.
- 주석과 UI 문구는 한국어.
- UI는 게임 에셋(Object_Panel 양피지·바 스프라이트 등)을 사용한다.
- 지정한 것 외의 무적 시간 추가, 보스 패턴 무효화 금지.
- 보스에게 들어가는 1회 피해는 160 이하, 보스 피해 상한(MaxDamage) 코드는 수정하지 않는다.

## 진행 방식
- 지시서에 "구현 전 보고"가 있으면 가정 목록과 계획만 먼저 보고하고 승인을 기다린다.
- 변경 후 Unity MCP로 컴파일하고 콘솔 오류를 확인한다.
- 플레이 확인을 못 했으면 못 했다고 보고한다.
- 답변은 한국어.
- Main.unity는 에디터에 저장 안 된 변경이 있을 수 있으니, 씬 값을 바꾼 작업 뒤에는 열린 씬 저장 여부를 확인한다.

## 검토 (역할 분담)
- 메인 작업(구현·수정·컴파일 확인)은 Claude Code가 맡는다.
- 플레이 확인(영상 포함)은 기본적으로 Claude가 직접 한다. 움직임·짧은 이펙트·소리 확인은 Claude가 Gemini 웹에 바로 맡긴다 (아래 참고).
- 코드 검토만 Codex에게 맡긴다. 결과는 참고 의견이며, 반영 여부는 사용자가 정한다.
- 명령 실행 전 PATH를 새로 읽는다: `$env:Path = [Environment]::GetEnvironmentVariable('Path','Machine') + ';' + [Environment]::GetEnvironmentVariable('Path','User')`
- PowerShell 실행 정책 때문에 `codex.cmd`처럼 `.cmd`를 붙여 실행한다.

### 플레이 영상 확인 (Claude 직접)
- 언제: 동작·연출·UI가 시간에 따라 지시서대로 움직이는지 확인해야 할 때 (스크린샷 한 장으로 부족할 때).
- 녹화: Unity Recorder(`com.unity.recorder` 4.0.3)로 플레이를 mp4로 녹화해 프로젝트 루트 `Recordings/`(git 제외)에 둔다. 영상은 짧게(30초 안팎, 19MB 이하).
  - 플레이 모드에서 Unity MCP `execute_code`(codedom)로 `RecorderControllerSettings` + `MovieRecorderSettings`(MP4, `GameViewInputSettings` 1280x720, `SetRecordModeToManual()`)를 만들어 `StartRecording()`하고, 컨트롤러를 `AppDomain.CurrentDomain.SetData("MCP_RECORDER", ctrl)`로 보관한다.
  - 장면을 조작한 뒤 같은 키로 꺼내 `StopRecording()`하고 나서 플레이 모드를 끈다. 시간 구간 모드는 게임 시간 기준이라 쓰지 않는다.
  - 고정 30fps로 매 프레임을 담아서, 에디터가 느리면 영상이 실제 시간보다 짧게 나온다.
- 조작:
  - 녹화 중 조작은 Unity MCP로 직접 입력한다 (이동, 공격, 필살기, 무기 스킬, 회피, 상점 등). 키 배치는 코드에서 확인한다.
  - 상황은 테스트 모드 버튼으로 먼저 만든 뒤 입력한다.
  - 입력이 반영됐는지 상태값(위치, 체력, 쿨타임 등)으로 확인한다.
  - 반영되지 않으면 방법을 바꿔 1회 재시도, 그래도 안 되면 '사용자 녹화 필요'로 보고.
- 확인: ffmpeg로 프레임을 뽑아(예: `ffmpeg -i 파일.mp4 -vf fps=2 Recordings/파일_%03d.png`, 또는 `tile`로 여러 장을 한 이미지에) Read로 직접 본다. 지시서 검수 항목별로 통과/실패와 프레임 시점을 보고한다.
- 확인이 끝난 녹화·프레임 파일은 지운다.
  - 단, Gemini에 맡긴 영상과 _prompt.txt는 Gemini 답변을 반영할 때까지 보관한다.
- 가능하면 Unity MCP로 게임 상태값(게이지, 스택, 체력, 타이머 등)도 함께 읽어 화면과 맞는지 확인한다.

### Gemini 웹 검토 (사용자 개인 Gemini Pro 계정, Claude가 직접 요청)
- 기본은 Claude 직접 확인이다. 아래처럼 프레임 확인의 약점에 해당하면 묻지 않고 Gemini에 바로 맡긴다 (2026-12-06 사용자 허락).
  - 애니메이션 끊김·어색함 등 움직임의 자연스러움
  - 0.1초 안팎의 짧은 이펙트·한두 프레임만 튀는 현상
  - 효과음 타이밍 (Claude는 소리를 확인할 수 없음)
- 절차: Claude가 녹화 영상과 `Recordings/파일_prompt.txt`(번호 매긴 확인 항목, 항목마다 통과/실패와 몇 초 지점을 답하라는 요청)를 만든다. Claude in Chrome으로 사용자가 로그인한 gemini.google.com을 새 탭에 열고, 모델은 Claude가 골라(영상 분석은 Pro 계열) 영상과 질문을 올린 뒤 답변을 읽어 반영한다.
- 보고에 Gemini 답변 요약과 Claude 판단을 함께 적는다.
- Claude는 Gemini API·Gemini CLI로 영상을 보내지 않는다 (사용자가 무료 API의 학습 사용을 원하지 않음). 웹(Gemini Pro 계정)만 쓴다.

## 완료 보고 형식
매 작업 끝에 아래 순서로 보고한다.
1. 변경 파일 목록
2. 변경 요약 3줄 이내
3. 측정 결과: 숫자 완료 조건마다 예상값 / 측정값
4. 플레이 확인: 프레임 직접 / 상태값 / Gemini / 못 함 + 확인한 항목 (소리 관련 항목은 '확인 불가' 표시)
5. Codex 결과: 코드 검토의 분류별 목록 (실행 안 했으면 생략)
6. 사용자 확인 포인트
   - 재현 순서(번호, 시작 위치·조작·기다릴 시간)
   - 화면에서 보여야 할 변화
7. 추가한 임시 장치 → HANDOFF.md 임시 항목 목록에 기록했는지

## 커밋
- 작업 하나 = 커밋 하나
- 순서: 구현 → (필요 시) Codex 검토 → 보고 → 사용자 '커밋' 지시 → 커밋
- push 하지 않는다
- 메시지: [MMDD_작업명] 변경 요약 한 줄

## HANDOFF 기록 규칙
- HANDOFF.md는 현재 값만 둔다. 값이 바뀌면 해당 시스템 항목의 문장을 고쳐 쓴다 (덧붙이지 않음).
- 바뀐 경위는 CHANGELOG.md 끝에 날짜·지시서 이름과 함께 추가한다.
- 임시 장치는 HANDOFF.md 임시 항목에 삭제 조건과 함께 적는다.

### 묶음 종료 시 /clear 안내
- 작업 묶음(함께 진행한 지시서 묶음)이 끝나 커밋까지 마치면, 보고 끝에 `/clear` 권장 여부를 한 줄로 말한다.
  - 권장: HANDOFF·CHANGELOG에 현재 상태가 다 기록되어 있고, 다음 묶음이 이번 대화 내용 없이도 진행 가능할 때
  - 보류: 미커밋 변경, 사용자 확인 대기 항목, HANDOFF에 아직 안 적은 경위가 남아 있을 때 (남은 것을 함께 적는다)
- 권장할 때는 /clear 뒤에 입력할 다음 지시 문장도 함께 제시한다 (예: "HANDOFF 읽고 02-5·02-6 구현 전 보고해줘").
