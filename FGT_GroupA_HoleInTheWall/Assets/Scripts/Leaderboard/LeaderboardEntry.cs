using System;
using UnityEngine;
using UnityEngine.Serialization;
using TMPro;

[Serializable]
public class LeaderboardEntry : MonoBehaviour
{
    public string PlayerName;
    public int Score;

    [FormerlySerializedAs("EmailText")]
    [SerializeField] TMP_Text NameText;
    [SerializeField] TMP_Text ScoreText;
    public void SetEntry(string playerName, int score)
    {
        PlayerName = playerName;
        Score = score;

        NameText.text = PlayerName;
        ScoreText.text = Score.ToString();
    }
}
