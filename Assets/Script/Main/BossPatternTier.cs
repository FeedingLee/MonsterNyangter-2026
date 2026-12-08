using System.Collections;

// 보스 패턴 등급: 견제 / 중간급 / 대형급
public enum BossPatternTier { Side, Mid, Big }

// 보스 패턴 등록 규약 (보스 프리팹에 이 인터페이스를 구현한 컴포넌트를 붙이면 BossPattern이 자동 등록)
public interface IBossPattern
{
    string PatternName { get; }          // 표시 이름 (테스트 모드·로그)
    BossPatternTier Tier { get; }        // 사이클 단계
    IEnumerator Run(BossPattern boss);   // 패턴 실행 (끝날 때까지 기다림)
}
