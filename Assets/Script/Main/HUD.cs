using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class HUD : MonoBehaviour
{
    public enum InfoType { Exp, Level, Kill, Time, Health }
    public InfoType type;

    Text myText;
    Slider mySlider;

    private void Awake()
    {
        myText = GetComponent<Text>();
        mySlider = GetComponent<Slider>();
        if (type == InfoType.Exp) SkinExpBar();
    }

    // 경험치 바를 다른 UI와 같은 금테 막대 그림으로 (그림이 없으면 예전 그대로)
    private void SkinExpBar()
    {
        RunConfig rc = RunConfig.Instance;
        if (rc == null || mySlider == null || rc.expBarBack == null || rc.expBarFill == null) return;
        Transform back = transform.Find("Background");
        Skin(back != null ? back.GetComponent<Image>() : null, rc.expBarBack, rc.expBarSlice);
        Skin(mySlider.fillRect != null ? mySlider.fillRect.GetComponent<Image>() : null, rc.expBarFill, rc.expBarSlice);
    }

    private static void Skin(Image image, Sprite sprite, float slice)
    {
        if (image == null) return;
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = slice * image.canvas.referencePixelsPerUnit / sprite.pixelsPerUnit;   // 막대가 얇아도 테두리가 찌그러지지 않게
    }

    private void LateUpdate() 
    {
        switch (type)
        {
            case InfoType.Exp:
                float curExp = GameManager.instance.exp;
                float maxExp = GameManager.instance.nextExp[Mathf.Min(GameManager.instance.level, GameManager.instance.nextExp.Length - 1)];
                mySlider.value = curExp / maxExp;
                break;
            case InfoType.Level:
                myText.text = string.Format("HR.{0:F0}", GameManager.instance.level); 
                break;
            case InfoType.Kill:
                myText.text = string.Format("{0:F0}", GameManager.instance.kill);
                break;
            case InfoType.Time:
                myText.enabled = !MorningChoice.IsOpen;      // 아침 선택지 제목과 같은 자리라 겹치지 않게
                if (GameManager.instance.isBossSpawn) break;
                float remainTime = GameManager.instance.maxGameTime - GameManager.instance.gameTime;
                int min = Mathf.FloorToInt(remainTime / 60);
                int sec = Mathf.FloorToInt(remainTime % 60);
                myText.text = string.Format("{0:D2}:{1:D2}", min, sec);
                break;
            case InfoType.Health:
                float curHealth = GameManager.instance.health;
                float maxHealth = GameManager.instance.maxHealth;
                mySlider.value = curHealth / maxHealth;
                break;
        }   
    }
}
