using System.Collections.Generic;
using UnityEngine;
using Sfx = AudioManager.Sfx;

// 테스트 모드 '소리' 갈래에 쓰는 효과음 안내: 언제 나는 소리인지 + 지금 연결된 클립 (게임과 같은 볼륨·높이)
// 새 효과음을 넣으면 여기에도 한 줄 추가 (이름 칸은 빠뜨려도 '기타'에 칸 이름으로 나옴)
public class SfxGuide
{
    public class Entry
    {
        public string group, when;
        public Sfx? slot;
        public AudioClip[] clips;
        public float volume = 1f, pitchMin = 1f, pitchMax = 1f, start;
        public bool rising;                                  // 획득음: 누를 때마다 한 음씩 (끝까지 가면 처음부터)
        private int next;

        // 클립이 여러 개면 누를 때마다 다음 것
        public AudioClip Play()
        {
            float pitch = rising ? SfxCatalog.Instance.PickupPitch(next % SfxCatalog.Instance.pickupScale.Length) : Random.Range(pitchMin, pitchMax);
            AudioClip clip = clips[next++ % clips.Length];
            AudioManager.instance.PreviewSfx(clip, volume, pitch, start);
            return clip;
        }

        public string Files
        {
            get
            {
                List<string> names = new List<string>();
                foreach (AudioClip c in clips) names.Add(Name(c));
                return string.Join(", ", names);
            }
        }
    }

    public readonly List<Entry> entries = new List<Entry>();
    private string group;

    public static string Name(AudioClip clip) => clip.name.Replace("[MHS]", "").Trim() + (clip.name.StartsWith("temp_") ? " (임시음)" : "");

    // own: 칸의 클립 대신 이 클립을 그 칸의 볼륨으로 (코인 전용음)
    private void Slot(Sfx id, string when, AudioClip own = null)
    {
        SfxCatalog.Slot s = SfxCatalog.Instance.Find(id);
        if (s == null || s.clips == null) return;
        Entry e = own != null ? Clip(when, s.volume, own) : Clip(when, 1f, s.clips);
        if (e == null) return;
        if (own == null) e.volume = s.volume;
        e.slot = id;
        e.pitchMin = s.pitchMin;
        e.pitchMax = s.pitchMax;
        e.rising = id == Sfx.Exe_Get;
    }

    private Entry Clip(string when, float volume, params AudioClip[] clips)
    {
        List<AudioClip> list = new List<AudioClip>();
        foreach (AudioClip c in clips) if (c != null && !list.Contains(c)) list.Add(c);
        if (list.Count == 0) return null;                    // 비어 있는 칸 (소리 없음 또는 이름 칸의 소리를 대신 씀)
        Entry e = new Entry { group = group, when = when, volume = volume * SfxCatalog.Instance.Gain(list[0]), clips = list.ToArray() };
        entries.Add(e);
        return e;
    }

    // 방금 난 소리가 어떤 상황의 소리인지 (이름 칸이 아니면 같은 클립을 쓰는 곳을 모두 적음)
    public string When(AudioManager.Heard heard)
    {
        string text = null;
        foreach (Entry e in entries)
        {
            if (System.Array.IndexOf(e.clips, heard.clip) < 0 || (heard.slot >= 0 ? e.slot != (Sfx)heard.slot : e.slot != null)) continue;
            text = text == null ? e.when : text + " / " + e.when;
        }
        return text ?? "목록에 없는 소리";
    }

    public SfxGuide()
    {
        RunConfig c = RunConfig.Instance;
        GimmickCatalog g = GimmickCatalog.Instance;
        TurretConfig t = TurretConfig.Instance;

        group = "획득 · 상자 · 레벨업";
        Slot(Sfx.Exe_Get, "경험치 줍기 (이어서 주우면 도레미로 높아짐, 여러 번 눌러 보기)");
        if (c.coinSound != null) Slot(Sfx.Exe_Get, "코인 줍기 (경험치와 이어서 함께 높아짐)", c.coinSound);
        Slot(Sfx.Player_LevelUp, "레벨업 창이 열릴 때, 시너지·완성 팝업, 업적 알림");
        Slot(Sfx.Chest_Appear, "보물상자가 떨어져 바닥에 닿을 때");
        Slot(Sfx.Chest_Open, "보물상자가 열릴 때");
        LevelUpReroll reroll = Object.FindAnyObjectByType<LevelUpReroll>(FindObjectsInactive.Include);
        if (reroll != null) Clip("레벨업 카드 리롤", 1f, reroll.sound);

        group = "버튼 · 아침 카드 · 상점";
        Slot(Sfx.Select, "버튼 클릭");
        Clip("상점 열기", 1f, c.shopOpenSound);
        Slot(Sfx.Card_Hover, "아침 카드에 마우스를 올릴 때");
        Slot(Sfx.Card_Confirm, "아침 카드를 고를 때");
        Clip("상점 카드 고르기·나가기", 1f, c.shopClickSound);
        Clip("상점 구매", 1f, c.shopBuySound);
        Slot(Sfx.Shop_Fail, "상점에서 코인이 모자랄 때");
        Slot(Sfx.NyanEaster, "이스터에그");

        group = "낮·밤 · 기지 · 포탑 · 군락";
        Clip("귀환 준비 시작", 1f, c.returnPrepSound);
        Slot(Sfx.Night_Start, "밤 시작");
        Slot(Sfx.Morning_Start, "아침 시작");
        Slot(Sfx.Quest_Success, "의뢰 성공 알림");
        Slot(Sfx.Quest_Fail, "의뢰 실패 알림");
        Clip("밤 대장 등장", 1f, c.bossUnitSound);
        Slot(Sfx.Base_Hit, "기지가 맞을 때");
        Slot(Sfx.Base_LowHp, "기지 체력 30% 이하 (한 판 1회)");
        Slot(Sfx.Base_Fall, "기지가 무너질 때");
        Slot(Sfx.Camp_Withdraw, "최종 보스 전에 캠프가 사라질 때");
        Slot(Sfx.Build_Tick, "포탑 건설 게이지가 차는 동안");
        Clip("포탑 완성", 1f, t.buildSound);
        foreach (TurretConfig.TurretType type in new[] { t.crossbow, t.sticky, t.ballista, t.dragon }) Clip("포탑 발사: " + type.name, 1f, type.fireSound);
        Clip("포탑 폭발탄이 터질 때", 1f, t.explodeSound);
        Clip("군락 등장", 1f, c.colonyAppearSound);
        Slot(Sfx.Nest_Hit, "군락을 때릴 때");
        Clip("군락 파괴", 1f, c.colonyBreakSound);
        Clip("군락을 못 없애고 낮이 끝날 때 경고", 1f, c.colonyWarningSound);
        Clip("캠프 비비기 처벌 발동", 1f, c.penaltySound);

        group = "플레이어 · 몬스터";
        Clip("회피할 때 (휘익)", 1f, c.dodgeSound);
        Slot(Sfx.Player_hit, "플레이어가 맞을 때");
        Slot(Sfx.Enemy_Hit, "몬스터가 맞을 때 (높이 무작위)");
        Slot(Sfx.Enemy_Dead, "몬스터를 쓰러뜨릴 때");
        Slot(Sfx.Mini_Appear, "중간보스 등장 문구가 뜰 때");
        Slot(Sfx.Big_Dead, "중간보스·밤 대장이 쓰러질 때 (처치음에 더해짐)");
        Slot(Sfx.Shield_Break, "보호막이 피해를 막고 깨질 때");
        Slot(Sfx.Chain_Lightning, "연쇄 번개가 나갈 때");
        Slot(Sfx.Launch_Land, "날려 보낸 몬스터가 땅에 떨어질 때");

        group = "무기 · 스킬 · 필살기";
        Slot(Sfx.Weapon_Melee, "쌍검·랜스 공격, 칼날 폭풍");
        Slot(Sfx.Weapon_Range, "활·보우건 발사");
        Slot(Sfx.Weapon_GreatSword, "대검 휘두르기, 랜스 꽂힘");
        Slot(Sfx.Weapon_Sniper, "대검 저스트 성공, 관통 섬광");
        Slot(Sfx.Weapon_ChargeMod, "메인무기 스킬 발동, 보우건 모드 전환");
        HeavyBowgunMainSettings bowgun = GameManager.instance != null && GameManager.instance.mainWeapon != null ? GameManager.instance.mainWeapon.heavyBowgun : null;
        if (bowgun != null)
        {
            Entry shot = Clip("헤비보우건 정밀 저격 발사", 1f, bowgun.sniperShotSound);
            if (shot != null) shot.start = bowgun.sniperShotSoundStart;
            Clip("헤비보우건 정밀 저격 장전", 1f, bowgun.shellDropSound);
        }
        UltimateManager u = Object.FindAnyObjectByType<UltimateManager>(FindObjectsInactive.Include);
        if (u != null)
        {
            Clip("필살기: 아이루", 1f, u.airu.useSound);
            Clip("필살기: 아이루 꿀벌레 회복", 1f, u.airu.healSound);
            Clip("필살기: 가자부", 1f, u.gajabu.useSound);
            Clip("필살기: 보와보와", 1f, u.bowabowa.useSound);
            Clip("필살기: 위글러", 1f, u.wiggler.useSound);
        }

        group = "보스";
        Slot(Sfx.Anj_DashYelling, "보스 돌진 예고·포효");
        Slot(Sfx.Anj_Dash, "보스 돌진");
        Slot(Sfx.Anj_Jump, "보스 점프");
        Slot(Sfx.Anj_Landing, "보스 착지·찍기");
        Slot(Sfx.Anj_Rock, "보스 돌 던지기");
        Slot(Sfx.Anj_Blade, "보스 칼날");
        Slot(Sfx.Anj_FireShoot, "보스 불꽃·레이저·불길");
        Slot(Sfx.Anj_Dead, "보스가 쓰러질 때");

        group = "능력 카드 · 소모품";
        Clip("시간 정지 시작", g.timeStopSfxVolume, g.timeStopSfx);
        Clip("시간 정지가 풀릴 때", g.timeStopEndSfxVolume, g.timeStopEndSfx);
        Clip("되감기 시작", g.rewindSfxVolume, g.rewindSfx);
        Clip("되감기 도착", g.rewindEndSfxVolume, g.rewindEndSfx);
        Clip("연쇄 번개 완성: 벼락", g.thunderSoundVolume, g.thunderSound != null ? g.thunderSound : c.bombSound);
        Clip("처치 폭발", g.explodeSoundVolume, c.bombSound);
        Clip("폭탄 통 폭발", 1f, c.bombSound);
        Clip("폭탄 통·마비 두꺼비 설치", 1f, c.placeSound);
        Clip("마비 두꺼비 발동", 1f, c.toadSound);
        Clip("음식 먹기", 1f, c.foodSound);
        Clip("코인 주머니", 1f, c.coinPouchSound);

        group = "기타";
        foreach (SfxCatalog.Slot s in SfxCatalog.Instance.slots)
            if (!entries.Exists(e => e.slot == s.id)) Slot(s.id, s.name);
    }
}
