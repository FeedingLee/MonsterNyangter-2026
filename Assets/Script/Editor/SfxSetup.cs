using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// 효과음 목록(Resources/SfxCatalog)을 만들고 빈 칸에 클립을 연결
// - 이미 클립이 있는 칸은 건드리지 않음 (바꾼 소리·볼륨 유지)
public static class SfxSetup
{
    private const string Mhs = "Assets/Assets Folder/MHS Asset/MHS SFX/[MHS] ";

    [MenuItem("MonNyang/효과음 빈 칸 연결")]
    public static void Run()
    {
        const string path = "Assets/Resources/SfxCatalog.asset";
        SfxCatalog c = AssetDatabase.LoadAssetAtPath<SfxCatalog>(path);
        if (c == null)
        {
            c = ScriptableObject.CreateInstance<SfxCatalog>();
            AssetDatabase.CreateAsset(c, path);
        }
        List<SfxCatalog.Slot> slots = new List<SfxCatalog.Slot>(c.slots);

        // 기존 효과음 (같은 클립이 두 번이면 그만큼 자주 나옴)
        Fill(slots, AudioManager.Sfx.Enemy_Dead, "몬스터 처치", 1f, 1f, 1f, Mhs + "Monster_Dead_1", Mhs + "Monster_Dead_1", Mhs + "Monster_Dead_2");
        Fill(slots, AudioManager.Sfx.Enemy_Hit, "몬스터 피격", 1f, 0.9f, 1.3f, Mhs + "Monster_Hit_1", Mhs + "Monster_Hit_1", Mhs + "Monster_Hit_2");
        Fill(slots, AudioManager.Sfx.Player_LevelUp, "레벨업", 0.71f, 1f, 1f, Mhs + "LevelUp");
        Fill(slots, AudioManager.Sfx.Weapon_Melee, "근접 무기", 1f, 1f, 1f, Mhs + "Enemy_hit_1", Mhs + "Enemy_hit_2", Mhs + "Enemy_hit_2");
        Fill(slots, AudioManager.Sfx.Select, "선택·클릭", 0.71f, 1f, 1f, "click-soft-1");
        Fill(slots, AudioManager.Sfx.Weapon_Range, "원거리 무기", 1f, 1f, 1f, Mhs + "Range_1", Mhs + "Range_2", Mhs + "Range_2");
        Fill(slots, AudioManager.Sfx.NyanEaster, "이스터에그", 0.75f, 1f, 1f, Mhs + "Beep~");
        Fill(slots, AudioManager.Sfx.Weapon_Sniper, "저격", 0.95f, 1f, 1f, Mhs + "Sniper_1", Mhs + "Sniper_1", Mhs + "Sniper_2");
        Fill(slots, AudioManager.Sfx.Weapon_GreatSword, "대검", 0.5f, 1f, 1f, Mhs + "GreatSword_1", Mhs + "GreatSword_1", Mhs + "GreatSword_2");
        Fill(slots, AudioManager.Sfx.Weapon_ChargeMod, "스킬 발동·모드 전환", 0.39f, 1f, 1f, Mhs + "Lance_ChargeMod_2");
        Fill(slots, AudioManager.Sfx.Anj_FireShoot, "보스 불꽃", 0.37f, 1f, 1f, Mhs + "Anj_FireShoot_2");
        Fill(slots, AudioManager.Sfx.Anj_Rock, "보스 바위", 0.47f, 1f, 1f, Mhs + "Anj_Rock");
        Fill(slots, AudioManager.Sfx.Anj_Blade, "보스 칼날", 0.69f, 1f, 1f, Mhs + "Anj_Blade_4");
        Fill(slots, AudioManager.Sfx.Anj_DashYelling, "보스 돌진 포효", 0.52f, 1f, 1f, Mhs + "Anj_DashYelling");
        Fill(slots, AudioManager.Sfx.Anj_Dash, "보스 돌진", 0.55f, 1f, 1f, Mhs + "Anj_Dash");
        Fill(slots, AudioManager.Sfx.Anj_Landing, "보스 착지", 0.68f, 1f, 1f, Mhs + "Anj_Landing");
        Fill(slots, AudioManager.Sfx.Anj_Dead, "보스 쓰러짐", 1f, 1f, 1f, Mhs + "Anj_Dead_2");
        Fill(slots, AudioManager.Sfx.Anj_Jump, "보스 점프", 0.53f, 1f, 1f, Mhs + "Anj_Jump_3");
        Fill(slots, AudioManager.Sfx.Exe_Get, "코인·경험치 획득", 1f, 1f, 2f, Mhs + "EXP_GET_4");
        Fill(slots, AudioManager.Sfx.Player_hit, "플레이어 피격", 0.84f, 1f, 1f, Mhs + "Player_Hit");

        // 행동 피드백 (볼륨은 후보마다 크기를 재서 맞춤)
        Fill(slots, AudioManager.Sfx.Chest_Appear, "보물상자 등장", 0.26f, 0.8f, 0.8f, "metalPot1");
        Fill(slots, AudioManager.Sfx.Chest_Open, "보물상자 열림", 0.61f, 1f, 1f, "achievement");
        Fill(slots, AudioManager.Sfx.Card_Hover, "아침 카드 마우스 올림", 0.45f, 1f, 1f, "hover-1");
        Fill(slots, AudioManager.Sfx.Card_Confirm, "아침 카드 선택", 0.37f, 1f, 1f, "confirm-2");
        Fill(slots, AudioManager.Sfx.Shop_Fail, "상점 코인 부족", 0.85f, 1f, 1f, "error-2");
        Fill(slots, AudioManager.Sfx.Build_Tick, "포탑 건설 틱", 0.29f, 1f, 1f, "chop");
        Fill(slots, AudioManager.Sfx.Base_Hit, "기지 피격", 0.77f, 1f, 1f, "impact_punch_medium_002_s02", "impact_punch_medium_003_s02", "impact_punch_medium_004_s02");
        Fill(slots, AudioManager.Sfx.Base_LowHp, "기지 체력 경고", 0.62f, 1f, 1f, "warning");
        Fill(slots, AudioManager.Sfx.Night_Start, "밤 시작", 0.34f, 1f, 1f, "Wind Spell Impact 3_s07");
        Fill(slots, AudioManager.Sfx.Morning_Start, "아침 시작", 0.39f, 1f, 1f, "notify-chime");

        // 소리가 없던 순간, 다른 용도의 소리를 빌려 쓰던 순간
        Fill(slots, AudioManager.Sfx.Shield_Break, "보호막 깨짐", 0.65f, 1f, 1f, "BreakGlass_03_s01");
        Fill(slots, AudioManager.Sfx.Chain_Lightning, "연쇄 번개", 0.39f, 0.95f, 1.1f, "ElectroZap_s01");
        Fill(slots, AudioManager.Sfx.Launch_Land, "날려 보낸 몬스터 착지", 0.65f, 0.9f, 1.1f, "dropLeather");
        Fill(slots, AudioManager.Sfx.Nest_Hit, "군락 타격", 0.5f, 0.9f, 1.15f, "wood_03");
        Fill(slots, AudioManager.Sfx.Quest_Success, "의뢰 성공", 0.44f, 1f, 1f, "success-2");
        Fill(slots, AudioManager.Sfx.Quest_Fail, "의뢰 실패", 0.71f, 1f, 1f, "error-3");
        Fill(slots, AudioManager.Sfx.Base_Fall, "기지 함락", 0.37f, 1f, 1f, "Earth Spell Impact 3_s07");
        Fill(slots, AudioManager.Sfx.Mini_Appear, "중간보스 등장", 0.36f, 1f, 1f, "Earth Spell Impact 5_s07");
        Fill(slots, AudioManager.Sfx.Big_Dead, "중간보스·대장 쓰러짐", 0.89f, 0.85f, 0.95f, "impact_punch_heavy_001_s02", "impact_punch_heavy_003_s02");
        Fill(slots, AudioManager.Sfx.Camp_Withdraw, "캠프 철수", 0.36f, 1f, 1f, "Wind Spell Impact 1_s07");
        slots.Find(x => x.id == AudioManager.Sfx.Weapon_GreatSword).neverMerge = true;   // 내려찍기 바로 뒤 후리기
        c.slots = slots.ToArray();
        EditorUtility.SetDirty(c);

        AssetDatabase.SaveAssets();
    }

    private static void Fill(List<SfxCatalog.Slot> slots, AudioManager.Sfx id, string name, float volume, float pitchMin, float pitchMax, params string[] clips)
    {
        SfxCatalog.Slot s = slots.Find(x => x.id == id);
        if (s == null)
        {
            s = new SfxCatalog.Slot { id = id, name = name, volume = volume, pitchMin = pitchMin, pitchMax = pitchMax };
            slots.Add(s);
        }
        if (s.clips != null && s.clips.Length > 0 && s.clips[0] != null) return;
        s.clips = System.Array.ConvertAll(clips, Load);
    }

    // 경로(확장자 없이) 또는 파일 이름으로 찾음
    private static AudioClip Load(string key)
    {
        AudioClip clip = null;
        if (key.Contains("/"))
        {
            clip = AssetDatabase.LoadAssetAtPath<AudioClip>(key + ".wav");
            if (clip == null) clip = AssetDatabase.LoadAssetAtPath<AudioClip>(key + ".mp3");
        }
        else
        {
            foreach (string guid in AssetDatabase.FindAssets(key + " t:AudioClip"))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(p) == key) { clip = AssetDatabase.LoadAssetAtPath<AudioClip>(p); break; }
            }
        }
        if (clip == null) Debug.LogError("효과음 파일을 찾지 못함: " + key);
        return clip;
    }

}
