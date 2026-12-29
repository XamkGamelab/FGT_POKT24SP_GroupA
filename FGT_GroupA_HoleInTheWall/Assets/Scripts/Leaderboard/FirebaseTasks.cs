using Firebase.Database;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

public class FirebaseTasks : Singleton<FirebaseTasks>
{
    async public Task<DataSnapshot> GetLeaders()
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var snapshot = await FirebaseDatabase.DefaultInstance
                .GetReference("leaderboards")
                .GetValueAsync();
            sw.Stop();
            UnityEngine.Debug.Log($"[NetTest] GetLeaders OK in {sw.ElapsedMilliseconds} ms");
            return snapshot;
        }
        catch (Exception ex)
        {
            sw.Stop();
            UnityEngine.Debug.LogWarning($"[NetTest] GetLeaders FAIL after {sw.ElapsedMilliseconds} ms: {ex.Message}");
            throw;
        }
    }

    async public Task<DataSnapshot> AddScoreToLeaders(string name, long score, int maxScores)
    {
        var swTx = Stopwatch.StartNew();

        Task<DataSnapshot> updateLeaderboards = FirebaseDatabase.DefaultInstance.GetReference("leaderboards").RunTransaction(mutableData => {
            List<object> leaders = mutableData.Value as List<object>;

            if (leaders == null)
            {
                leaders = new List<object>();
            }
            else if (mutableData.ChildrenCount >= maxScores)
            {
                object entryWithLowestScore = leaders.OrderBy(entry => (long)((Dictionary<string, object>)entry)["score"]).FirstOrDefault();
                long minScore = (long)((Dictionary<string, object>)entryWithLowestScore)["score"];
                if (minScore > score)
                    // The new score is lower than the existing 5 scores, abort.
                    return TransactionResult.Abort();
                else
                    // Remove the lowest score.
                    leaders.Remove(entryWithLowestScore);
            }

            // Add the new high score.
            Dictionary<string, object> newScoreMap = new Dictionary<string, object>();
            newScoreMap["score"] = score;
            newScoreMap["name"] = name;
            leaders.Add(newScoreMap);

            leaders = leaders.OrderByDescending(entry => (long)((Dictionary<string, object>)entry)["score"]).ToList();

            mutableData.Value = leaders;
            return TransactionResult.Success(mutableData);
        });

        try
        {
            await updateLeaderboards;
            swTx.Stop();
            UnityEngine.Debug.Log($"[NetTest] AddScoreToLeaders OK in {swTx.ElapsedMilliseconds} ms");
            return updateLeaderboards.Result;
        }
        catch (DatabaseException de)
        {
            swTx.Stop();
            UnityEngine.Debug.LogWarning($"[NetTest] AddScoreToLeaders DB error after {swTx.ElapsedMilliseconds} ms: {de.Message}");
            return null;
        }
        catch (AggregateException ae)
        {
            swTx.Stop();
            string msg = ae.InnerException != null ? ae.InnerException.Message : ae.Message;
            UnityEngine.Debug.LogWarning($"[NetTest] AddScoreToLeaders agg error after {swTx.ElapsedMilliseconds} ms: {msg}");
            return null;
        }
    }
}
