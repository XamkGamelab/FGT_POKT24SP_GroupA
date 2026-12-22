using Firebase.Database;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

public class FirebaseTasks : Singleton<FirebaseTasks>
{
    async public Task<DataSnapshot> GetLeaders()
    {
        return await FirebaseDatabase.DefaultInstance
            .GetReference("leaderboards")
            .GetValueAsync();
    }

    async public Task<DataSnapshot> AddScoreToLeaders(string name, long score, int maxScores)
    {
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
            return updateLeaderboards.Result;
        }
        catch(DatabaseException de)
        {
            Debug.LogWarning(de.Message);
            return null;
        }
        catch (AggregateException ae)
        {
            Debug.LogWarning(ae.InnerException.Message);
            return null;
        }

    }
}
