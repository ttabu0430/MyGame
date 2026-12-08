using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using static UIKit;

// 임시 타이틀 화면: 게임 시작 / 설정 / 종료
public class TitleScreen : MonoBehaviour
{
    public string gameScene = "Village";
    RectTransform settings;

    void Awake()
    {
        Time.timeScale = 1f;
        EnsureEventSystem();
        var canvas = MakeCanvas("TitleCanvas", 0);

        var bg = MakeRect("Background", canvas, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        Stretch(bg);
        Img(bg, new Color(0.06f, 0.05f, 0.09f));

        var center = new Vector2(0.5f, 0.5f);
        Txt(canvas, "(제목 미정)", 84, TextAnchor.MiddleCenter, Accent, center, center, new Vector2(0, 220), new Vector2(1200, 120)).fontStyle = FontStyle.Bold;
        Txt(canvas, "고물상에서 산 유물 하나로 던전에 도전하다", 26, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.6f), center, center, new Vector2(0, 140), new Vector2(1200, 40));

        var size = new Vector2(360, 70);
        MakeButton(canvas, "게임 시작", center, new Vector2(0, 0), size, () => SceneManager.LoadScene(gameScene));
        MakeButton(canvas, "설정", center, new Vector2(0, -90), size, () => settings.gameObject.SetActive(true));
        MakeButton(canvas, "종료", center, new Vector2(0, -180), size, Quit);

        settings = SettingsWindow(canvas, () => settings.gameObject.SetActive(false));
        settings.gameObject.SetActive(false);
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && settings.gameObject.activeSelf)
            settings.gameObject.SetActive(false);
    }

    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
