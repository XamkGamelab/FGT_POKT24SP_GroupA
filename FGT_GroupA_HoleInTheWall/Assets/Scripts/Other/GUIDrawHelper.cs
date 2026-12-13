using UnityEngine;

public class GUIDrawHelper : SingletonMono<GUIDrawHelper>
{
    [SerializeField] private int instructionFontSize = 26;
    [SerializeField] private int countdownFontSize = 100;
    [SerializeField] private float topOffset = 40f;
    [SerializeField] private float instructionHeight = 100f;

    private string instruction = string.Empty;
    private int countdownValue;
    private bool isVisible;
    private bool showCountdown;
    private GUIStyle instructionStyle;
    private GUIStyle countdownStyle;

    public void ShowInstruction(string message)
    {
        instruction = message;
        showCountdown = false;
        isVisible = !string.IsNullOrEmpty(message);
    }

    public void ShowCountdown(string message, int value)
    {
        instruction = message;
        countdownValue = value;
        showCountdown = true;
        isVisible = true;
    }

    public void UpdateCountdown(int value)
    {
        if (!isVisible || !showCountdown)
            return;

        countdownValue = value;
    }

    public void Hide()
    {
        instruction = string.Empty;
        countdownValue = 0;
        showCountdown = false;
        isVisible = false;
    }

    private void OnGUI()
    {
        if (!isVisible)
            return;

        EnsureStyles();

        float width = Mathf.Min(Screen.width - 32f, 900f);
        float left = (Screen.width - width) * 0.5f;
        GUI.Label(new Rect(left, topOffset, width, instructionHeight), instruction, instructionStyle);

        if (showCountdown)
        {
            GUI.Label(
                new Rect(Screen.width * 0.5f - 150f, Screen.height * 0.5f - 120f, 300f, 240f),
                countdownValue.ToString(),
                countdownStyle
            );
        }
    }

    private void EnsureStyles()
    {
        if (instructionStyle == null)
        {
            instructionStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = instructionFontSize,
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            instructionStyle.normal.textColor = Color.white;
        }

        if (countdownStyle == null)
        {
            countdownStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = countdownFontSize,
                fontStyle = FontStyle.Bold
            };
            countdownStyle.normal.textColor = Color.white;
        }
    }
}
