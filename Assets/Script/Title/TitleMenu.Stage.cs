using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 스테이지 선택 화면: 왼쪽 스테이지 목록, 오른쪽 선택한 스테이지 정보
// 잠긴 스테이지는 검게 + 자물쇠만 (이름·정보 숨김, 선택 불가). 데이터가 없는 항목은 비워 둠. 별점·평가 표시는 없음
public partial class TitleMenu
{
    private class StageRow
    {
        public Image frame;
        public Text name;
        public int index;
    }

    private readonly List<StageRow> stageRows = new List<StageRow>();
    private int stageIndex = -1;

    private Text stageName, stageDescription, stageLevel, stageCharacter;
    private Image stageImage, stageCharacterIcon, stageDescriptionBand;
    private AspectRatioFitter stageImageFit;
    private RectTransform stageMonsters, stageRewards;
    private Button departButton;

    private CanvasGroup BuildStageSelect()
    {
        gc = GemCatalog.Instance;                            // 보상 표시용 (젬 화면보다 먼저 만들어짐)
        RectTransform panel = NewPanel("Stage Select");
        Header(panel, "스테이지 선택");
        BuildStageList(panel);
        BuildStageDetail(panel);

        // 선택한 캐릭터 (아래 가운데 판)
        Image plate = Frame("Character Plate", panel, gc.buttonBrown, Vector4.zero, Color.white, new Vector2(0.5f, 0f), new Vector2(0f, cat.bottomButtonMargin.y), new Vector2(460f, cat.bottomButtonSize.y));
        stageCharacterIcon = Icon("Character Icon", plate.transform, null, Center, new Vector2(-165f, 3f), new Vector2(60f, 62f));
        stageCharacter = Label("Character", plate.transform, "", cat.stageBodyFontSize, cat.lightTextColor, TextAnchor.MiddleLeft,
            Center, new Vector2(45f, 0f), new Vector2(340f, 50f), true);

        BottomButton(panel, "돌아가기", false, false, cat.iconBack, () => Show(characterPanel));
        departButton = BottomButton(panel, "출발", true, true, cat.iconPlay, OnDepart);
        return panel.GetComponent<CanvasGroup>();
    }

    private void BuildStageList(RectTransform panel)
    {
        Image box = Frame("Stage List", panel, cat.ornatePanel, Vector4.zero, Color.white, Center, cat.stageListPosition, cat.stageListSize);

        // 스크롤 목록 (스테이지가 늘어나면 아래로 이어짐)
        RectTransform view = Stretch(NewRect("Viewport", box.rectTransform), 34f);
        view.gameObject.AddComponent<RectMask2D>();
        Image hit = view.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);

        RectTransform content = NewRect("Content", view);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = content.offsetMax = Vector2.zero;
        VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = cat.stageRowGap;
        layout.padding = new RectOffset(4, 4, 6, 6);
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = view;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;

        for (int i = 0; i < cat.stages.Count; i++)
        {
            stageRows.Add(MakeStageRow(content, i));
        }
    }

    private StageRow MakeStageRow(RectTransform content, int index)
    {
        MenuCatalog.StageEntry s = cat.stages[index];
        StageRow row = new StageRow { index = index };
        row.frame = Frame("Stage " + (index + 1), content, s.playable ? cat.rowNormal : cat.rowLocked, Vector4.zero, Color.white,
            Center, Vector2.zero, cat.stageRowSize);
        Vector2 size = cat.stageRowSize;

        // 왼쪽 작은 그림(잠긴 줄은 자물쇠) + 오른쪽 번호·이름
        const float side = 26f, space = 18f;
        Vector2 thumb = cat.stageThumbSize;
        float thumbX = -size.x * 0.5f + side + thumb.x * 0.5f;
        float textWidth = size.x - side * 2f - thumb.x - space;
        float textX = size.x * 0.5f - side - textWidth * 0.5f;
        if (!s.playable)
        {
            Icon("Lock", row.frame.transform, LockSprite, Center, new Vector2(thumbX, 0f), new Vector2(46f, 52f));
            Label("Number", row.frame.transform, "스테이지 " + (index + 1), cat.stageBodyFontSize, new Color(cat.lightTextColor.r, cat.lightTextColor.g, cat.lightTextColor.b, 0.45f),
                TextAnchor.MiddleLeft, Center, new Vector2(textX, 0f), new Vector2(textWidth, 44f), false);
            return row;
        }

        (Image thumbImage, AspectRatioFitter thumbFit, _) = Picture("Thumb", row.frame.transform, new Vector2(thumbX, 0f), thumb, 5f, cat.stageFrameScale * 1.8f);
        thumbImage.sprite = s.image;
        thumbImage.enabled = s.image != null;
        if (s.image != null) thumbFit.aspectRatio = s.image.rect.width / s.image.rect.height;
        Label("Number", row.frame.transform, "스테이지 " + (index + 1), cat.stageBodyFontSize - 4, cat.headerTextColor,
            TextAnchor.MiddleLeft, Center, new Vector2(textX, 22f), new Vector2(textWidth, 38f), false);
        row.name = Label("Name", row.frame.transform, s.displayName, cat.stageBodyFontSize + 2, cat.darkTextColor,
            TextAnchor.MiddleLeft, Center, new Vector2(textX, -16f), new Vector2(textWidth, 44f), false);
        FitOneLine(row.name, cat.stageBodyFontSize + 2, 18, textWidth);

        row.frame.raycastTarget = true;
        Button button = row.frame.gameObject.AddComponent<Button>();
        button.targetGraphic = row.frame;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = button.colors;
        colors.normalColor = cat.buttonNormalTint;
        colors.highlightedColor = Color.white;
        colors.pressedColor = cat.buttonPressedTint;
        colors.selectedColor = cat.buttonNormalTint;
        button.colors = colors;
        button.onClick.AddListener(PlayClick);
        button.onClick.AddListener(() => SelectStage(index));
        MenuButtonFx fx = row.frame.gameObject.AddComponent<MenuButtonFx>();
        fx.target = button;
        return row;
    }

    // 나무 판(woodPanel)에서 나무 부분만 테두리로 쓰는 9분할 (원래 경계 48에는 안쪽 종이가 섞여 있어 그림 둘레에 띠가 보임)
    private Sprite woodFrame;
    private Sprite WoodFrame
    {
        get
        {
            if (woodFrame == null)
                woodFrame = Sprite.Create(gc.woodPanel.texture, gc.woodPanel.rect, Vector2.one * 0.5f, gc.woodPanel.pixelsPerUnit, 0, SpriteMeshType.FullRect, cat.stageFrameBorder);
            return woodFrame;
        }
    }

    // 그림 칸: 비율을 지키며 칸을 꽉 채우고(넘치면 잘림) 나무 테두리를 위에 덮음. frame: 테두리가 바깥으로 나오는 두께
    private (Image, AspectRatioFitter, RectTransform) Picture(string name, Transform parent, Vector2 pos, Vector2 size, float frame, float frameScale)
    {
        RectTransform holder = NewRect(name, parent, Center, pos, size);
        Image box = Stretch(NewRect("Mask", holder), 0f).gameObject.AddComponent<Image>();
        box.color = cat.emptyAreaColor;
        box.raycastTarget = false;
        box.gameObject.AddComponent<RectMask2D>();
        Image image = Icon("Image", box.rectTransform, null, Center, Vector2.zero, size);
        image.enabled = true;
        image.preserveAspect = false;
        AspectRatioFitter fit = image.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = 16f / 9f;
        if (gc.woodPanel != null)
        {
            Image edge = Frame("Frame", holder, WoodFrame, Vector4.zero, Color.white, Center, Vector2.zero, size + Vector2.one * frame * 2f);
            edge.fillCenter = false;
            edge.pixelsPerUnitMultiplier = cat.pixelScale * frameScale;
        }
        return (image, fit, box.rectTransform);
    }

    private void BuildStageDetail(RectTransform panel)
    {
        Vector2 size = cat.stageDetailSize;
        Image card = Frame("Stage Detail", panel, cat.parchment, Vector4.zero, Color.white, Center, cat.stageDetailPosition, size);
        RectTransform r = card.rectTransform;
        float pad = 44f, inner = size.x - pad * 2f;
        int body = cat.stageBodyFontSize;

        // 이름 (왼쪽) + 권장 레벨 (오른쪽, 데이터가 있을 때만)
        stageName = Label("Name", r, "", cat.stageNameFontSize, cat.darkTextColor, TextAnchor.MiddleLeft, Center, Vector2.zero, Vector2.zero, false);
        Place(stageName.rectTransform, pad + 6f, pad - 4f, new Vector2(inner * 0.65f, 56f));
        stageLevel = Label("Level", r, "", body, cat.headerTextColor, TextAnchor.MiddleRight, Center, Vector2.zero, Vector2.zero, false);
        Place(stageLevel.rectTransform, pad + inner * 0.65f, pad - 4f, new Vector2(inner * 0.35f - 6f, 56f));

        // 대표 이미지 칸 (데이터가 없으면 빈 칸)
        float imageTop = pad + 62f;
        Vector2 imageSize = new Vector2(Mathf.Min(cat.stageImageSize.x, inner), cat.stageImageSize.y);
        RectTransform imageHolder;
        (stageImage, stageImageFit, imageHolder) = Picture("Image Box", r, Vector2.zero, imageSize, cat.stageImageFrame, cat.stageFrameScale);
        Place((RectTransform)imageHolder.parent, pad + (inner - imageSize.x) * 0.5f, imageTop, imageSize);

        // 설명: 그림 아래쪽 어두운 띠 위에 (데이터가 있을 때만)
        stageDescriptionBand = Icon("Description Band", imageHolder, null, new Vector2(0.5f, 0f), new Vector2(0f, 38f), new Vector2(imageSize.x, 76f));
        stageDescriptionBand.enabled = true;
        stageDescriptionBand.preserveAspect = false;
        stageDescriptionBand.color = new Color(0f, 0f, 0f, 0.55f);
        stageDescription = Label("Description", stageDescriptionBand.transform, "", body, cat.lightTextColor, TextAnchor.MiddleLeft, Center, Vector2.zero, new Vector2(imageSize.x - 40f, 70f), false);

        // 정보 두 칸: 등장 몬스터 / 클리어 보상
        float top = imageTop + imageSize.y + 26f, height = size.y - top - pad + 6f, gap = 20f;
        float leftWidth = Mathf.Round((inner - gap) * 0.64f), rightWidth = inner - gap - leftWidth;
        RectTransform left = InfoBox(r, "주요 등장 몬스터", pad, top, new Vector2(leftWidth, height));
        RectTransform right = InfoBox(r, "클리어 보상", pad + leftWidth + gap, top, new Vector2(rightWidth, height));
        float rowTop = 76f, rowHeight = height - rowTop - 22f;
        stageMonsters = IconRow("Monsters", left, 28f, rowTop + (rowHeight - cat.stageIconSize.y) * 0.5f, leftWidth - 56f);
        stageRewards = NewRect("Rewards", right);
        Place(stageRewards, 28f, rowTop, new Vector2(rightWidth - 56f, rowHeight));
    }

    private RectTransform InfoBox(Transform parent, string title, float left, float top, Vector2 size)
    {
        Image box = Frame("Box " + title, parent, PlainPaper, Vector4.zero, cat.stageBoxTint, Center, Vector2.zero, size);
        Place(box.rectTransform, left, top, size);
        SectionTitle(box.transform, title, 28f, 20f, size.x - 56f);
        Divider(box.transform, 28f, 64f, size.x - 56f);
        return box.rectTransform;
    }

    // 보상 한 줄: 그림 + 글자
    // iconScale: 그림 둘레에 빈 여백이 있는 그림(특수 젬)을 여백만큼 더 키우는 배율
    private void RewardRow(int index, Sprite icon, string text, float iconScale = 1f)
    {
        float h = stageRewards.sizeDelta.y * 0.5f, size = Mathf.Min(cat.stageRewardSlotSize, h - 4f);
        Image slot = Frame("Slot", stageRewards, cat.slot, cat.slotBorder, Color.white, Center, Vector2.zero, Vector2.zero);
        Place(slot.rectTransform, 0f, h * index + (h - size) * 0.5f, Vector2.one * size);
        Icon("Icon", slot.transform, icon, Center, Vector2.zero, Vector2.one * size * cat.stageRewardFill * iconScale);
        Text t = Label("Text", stageRewards, text, cat.stageBodyFontSize, cat.darkTextColor, TextAnchor.MiddleLeft, Center, Vector2.zero, Vector2.zero, false);
        float width = stageRewards.sizeDelta.x - size - 16f;
        Place(t.rectTransform, size + 16f, h * index, new Vector2(width, h));
        FitOneLine(t, cat.stageBodyFontSize, 16, width);
    }

    // 클리어 보상: 직접 적은 보상이 있으면 그것, 없으면 실제 지급 규칙(GemCatalog)에서
    private void FillRewards(MenuCatalog.StageEntry s)
    {
        ClearChildren(stageRewards);
        if (s == null) return;
        if (!string.IsNullOrEmpty(s.rewardText))
        {
            RewardRow(0, s.rewardIcons != null && s.rewardIcons.Length > 0 ? s.rewardIcons[0] : null, s.rewardText);
            return;
        }
        RewardRow(0, gc.gems.Count > 0 ? gc.gems[0].icon : null, "일반 젬");
        RewardRow(1, gc.SpecialIcon(StatCategory.Attack), "특수 젬", cat.stageSpecialGemScale);
    }

    private RectTransform IconRow(string name, Transform parent, float left, float top, float width)
    {
        RectTransform row = NewRect(name, parent);
        Place(row, left, top, new Vector2(width, cat.stageIconSize.y));
        HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 12f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        return row;
    }

    private void FillIcons(RectTransform row, Sprite[] icons, int bossCount)
    {
        for (int i = row.childCount - 1; i >= 0; i--)
        {
            Destroy(row.GetChild(i).gameObject);
        }
        if (icons == null)
            return;
        for (int i = 0; i < icons.Length; i++)
        {
            if (icons[i] == null) continue;
            Image slotImage = Frame("Slot", row, cat.slot, cat.slotBorder, i >= icons.Length - bossCount ? cat.stageBossSlotTint : Color.white, Center, Vector2.zero, cat.stageIconSize);
            Icon("Icon", slotImage.transform, icons[i], Center, Vector2.zero, cat.stageIconSize * cat.stageIconFill);
        }
    }

    // ---------------- 동작 ----------------
    private void OnStageOpen()
    {
        if (stageIndex < 0 || stageIndex >= cat.stages.Count || !cat.stages[stageIndex].playable)
        {
            stageIndex = cat.stages.FindIndex(s => s.playable);
        }
        RefreshStage();

        MenuCatalog.CharacterEntry c = SelectedCharacter;
        stageCharacterIcon.sprite = c.Portrait;
        stageCharacterIcon.enabled = c.Portrait != null;
        stageCharacter.text = "선택한 캐릭터  " + c.displayName;
    }

    private void SelectStage(int index)
    {
        if (index < 0 || index >= cat.stages.Count || !cat.stages[index].playable)
            return;
        stageIndex = index;
        RefreshStage();
    }

    private void RefreshStage()
    {
        foreach (StageRow row in stageRows)
        {
            if (!cat.stages[row.index].playable)
                continue;
            bool selected = row.index == stageIndex;
            row.frame.sprite = Sliced(selected ? cat.rowSelected : cat.rowNormal, Vector4.zero);
        }

        bool has = stageIndex >= 0;
        departButton.interactable = has;
        MenuCatalog.StageEntry s = has ? cat.stages[stageIndex] : null;
        stageName.text = has ? s.displayName : "";
        stageImage.sprite = has ? s.image : null;
        stageImage.enabled = has && s.image != null;
        if (stageImage.enabled) stageImageFit.aspectRatio = s.image.rect.width / s.image.rect.height;
        stageDescription.text = has ? s.description : "";
        stageDescriptionBand.gameObject.SetActive(has && !string.IsNullOrEmpty(s.description));
        stageLevel.text = has && !string.IsNullOrEmpty(s.recommendedLevel) ? "권장 레벨 " + s.recommendedLevel : "";
        FillIcons(stageMonsters, has ? s.monsterIcons : null, has ? s.bossIconCount : 0);
        FillRewards(s);
    }

    private void OnDepart()
    {
        if (busy || launching || stageIndex < 0 || cat.characters.Count == 0 || !SelectedCharacter.IsUnlocked)
            return;
        MenuCatalog.StageEntry s = cat.stages[stageIndex];
        string scene = string.IsNullOrEmpty(s.sceneName) ? "Main" : s.sceneName;
        StartCoroutine(LaunchRoutine(SelectedCharacter.playerId, stageIndex, scene));
    }
}
