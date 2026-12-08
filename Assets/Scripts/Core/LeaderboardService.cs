using System;
using System.Collections;
using System.Collections.Generic;
using NutriMind.Network;
using UnityEngine;

namespace NutriMind.Core
{
    [Serializable]
    public class LeaderboardEntry
    {
        public int rank;
        public string studentId;
        public string displayName;
        public int grade;
        public int points;
        public int level;
        public string rankTitle;
        public bool isCurrentUser;
    }

    /// <summary>
    /// Provides leaderboard rankings from the server (GET /api/v1/game/leaderboard): the learner ranked against the
    /// classmates who share an open classroom with them. When the server cannot be asked (offline sign-in, no
    /// internet) or refuses, the board holds only the learner's own entry and a notice explaining why.
    /// </summary>
    public static class LeaderboardService
    {
        const string OfflineNotice = "Connect to the internet to see how you rank against your classmates.";
        const string DisabledNotice = "The leaderboard is turned off by your school.";
        const string ErrorNotice = "The leaderboard could not be loaded. Please try again later.";

        /// <summary>
        /// Loads the board and calls onComplete with the entries (best first) and a notice to show above them,
        /// or null when the board came from the server.
        /// </summary>
        public static void GetLeaderboard(Action<List<LeaderboardEntry>, string> onComplete)
        {
            if (onComplete == null) return;

            var session = GameSession.Instance;
            bool canAskServer = ApiSession.HasToken && session != null && session.IsSignedIn && ApiSession.IsFor(session.StudentId);
            if (!canAskServer)
            {
                onComplete(OnlyCurrentPlayer(), OfflineNotice);
                return;
            }

            SyncService.Run(Fetch(onComplete));
        }

        static IEnumerator Fetch(Action<List<LeaderboardEntry>, string> onComplete)
        {
            ApiResult result = null;
            yield return ApiClient.GetLeaderboard(r => result = r);

            if (result != null && result.Success)
            {
                LeaderboardResponse response = null;
                try
                {
                    response = result.Parse<LeaderboardResponse>();
                }
                catch (Exception e)
                {
                    Debug.LogWarning("NutriMind leaderboard: could not read the server's answer: " + e.Message);
                }

                if (response != null)
                {
                    onComplete(FromServer(response), null);
                    yield break;
                }
            }

            string notice = result == null || result.IsServerUnreachable ? OfflineNotice
                : result.StatusCode == 403 ? DisabledNotice
                : ErrorNotice;
            onComplete(OnlyCurrentPlayer(), notice);
        }

        static List<LeaderboardEntry> FromServer(LeaderboardResponse response)
        {
            var entries = new List<LeaderboardEntry>();
            bool currentPlayerListed = false;

            if (response.data != null)
            {
                for (int i = 0; i < response.data.Count; i++)
                {
                    LeaderboardRowData row = response.data[i];
                    if (row == null) continue;
                    entries.Add(FromRow(row));
                    if (row.is_current_user) currentPlayerListed = true;
                }
            }

            // The learner is below the top of the board: show their own row at the end.
            LeaderboardRowData me = response.meta != null ? response.meta.me : null;
            if (!currentPlayerListed && me != null && me.id > 0)
            {
                entries.Add(FromRow(me));
            }

            return entries;
        }

        static LeaderboardEntry FromRow(LeaderboardRowData row)
        {
            string name = string.IsNullOrEmpty(row.name) ? "Learner" : row.name;
            return new LeaderboardEntry
            {
                rank = row.rank,
                studentId = row.id.ToString(),
                displayName = row.is_current_user ? name + " (You)" : name,
                grade = row.grade,
                points = row.points,
                level = Mathf.Max(1, row.level),
                rankTitle = RankTitleForLevel(Mathf.Max(1, row.level)),
                isCurrentUser = row.is_current_user
            };
        }

        static List<LeaderboardEntry> OnlyCurrentPlayer()
        {
            var entries = new List<LeaderboardEntry>();
            var session = GameSession.Instance;
            if (session == null || !session.IsSignedIn) return entries;

            ProfileData me = ApiSession.IsFor(session.StudentId) ? ApiSession.Profile : null;
            int points = me != null ? me.total_points : session.Save.totalPoints;
            int level = (me != null && me.level > 0) ? me.level : session.GetStudentLevel();
            int grade = (me != null && me.grade > 0) ? me.grade : session.Grade;
            string name = me != null && !string.IsNullOrEmpty(me.name) ? me.name
                : me != null && !string.IsNullOrEmpty(me.username) ? me.username
                : (string.IsNullOrEmpty(session.StudentId) ? "You" : session.StudentId);

            entries.Add(new LeaderboardEntry
            {
                rank = 1,
                studentId = session.StudentId,
                displayName = name + " (You)",
                grade = grade,
                points = points,
                level = level,
                rankTitle = RankTitleForLevel(level),
                isCurrentUser = true
            });
            return entries;
        }

        static string RankTitleForLevel(int level)
        {
            switch (level)
            {
                case 1: return "Apprentice Learner";
                case 2: return "Curious Explorer";
                case 3: return "Knowledge Seeker";
                case 4: return "Honor Scholar";
                case 5: return "Master Scholar";
                default: return "NutriMind Scholar";
            }
        }
    }
}
