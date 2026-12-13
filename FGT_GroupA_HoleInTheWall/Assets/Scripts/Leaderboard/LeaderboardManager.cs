using Firebase.Database;
using System;
using System.Collections.Generic;
using UniRx;
using UnityEngine;
using UnityEngine.Events;

public class LeaderboardManager : SingletonMono<LeaderboardManager>
{
    private List<LeaderboardEntry> leaderboardEntries = new List<LeaderboardEntry>();

    [SerializeField] private int maxScores = 10;
    [SerializeField] private LeaderboardEntry leaderBoardEntry = null;
    [SerializeField] private Transform leaderBoardContainer = null;

    public static readonly UnityEvent<string, int> SubmitScoreEvent = new UnityEvent<string, int>();

    private void Awake()
    {
        SubmitScoreEvent.AddListener(SubmitScore);

        FirebaseTasks.Instance.GetLeaders()
            .ToObservable()
            .ObserveOnMainThread()
            .Subscribe(
                leaderboardData =>
                {
                    if (leaderboardData != null && leaderboardData.Exists)
                        DisplayEntries(leaderboardData);
                },
                Debug.LogException);
    }

    private void CleanEntries()
    {
        foreach(LeaderboardEntry entry in leaderboardEntries)
        {
            Destroy(entry.gameObject);
        }

        leaderboardEntries.Clear();
    }
    private void SubmitScore(string playerName, int score)
    {
        if (string.IsNullOrWhiteSpace(playerName))
        {
            Debug.LogWarning("Enter a name before submitting a leaderboard score.");
            return;
        }

        FirebaseTasks.Instance.AddScoreToLeaders(
            playerName.Trim(),
            score,
            maxScores).
            ToObservable().ObserveOnMainThread().Subscribe(
            onSuccess =>
            {
                if (onSuccess == null)
                {
                    Debug.LogWarning("Could not save the leaderboard score.");
                    return;
                }

                DisplayEntries(onSuccess);
            },
            onError => Debug.LogException(onError));
    }

    private void DisplayEntries(DataSnapshot leaderboardData)
    {
        CleanEntries();

        string json = "{\"leaderboardList\":" + leaderboardData.GetRawJsonValue() + "}";
        Leaderboard parsedData = JsonUtility.FromJson<Leaderboard>(json);
        if (parsedData == null || parsedData.leaderboardList == null)
        {
            Debug.LogWarning("Could not parse leaderboard data.");
            return;
        }

        parsedData.leaderboardList.ForEach(entryData =>
        {
            LeaderboardEntry entry = Instantiate(leaderBoardEntry, leaderBoardContainer);
            entry.SetEntry(entryData.name, entryData.score);
            leaderboardEntries.Add(entry);
        });
    }

    public class Leaderboard
    {
        public List<LeaderboardEntryJSON> leaderboardList;
    }

    [Serializable]
    public class LeaderboardEntryJSON
    {
        public string name;
        public int score;
        public LeaderboardEntryJSON(string name, int score)
        {
            this.name = name;
            this.score = score;
        }
    }
}
