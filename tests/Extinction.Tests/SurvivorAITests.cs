using Extinction.Core;
using Extinction.Survivors;
using Xunit;

namespace Extinction.Tests
{
    public class SurvivorAITests
    {
        private static WorldPosition P(float x, float y, float z = 0f)
        {
            return new WorldPosition(x, y, z);
        }

        private static SurvivorStatus Survivor(SurvivorType type, SurvivorFaction faction)
        {
            return new SurvivorStatus(1, type, faction, P(0, 0), 0)
            {
                MaxHealth = 100,
                Health = 100
            };
        }

        private static SurvivorPerception CalmLeader(float leaderDist = 10f)
        {
            return new SurvivorPerception
            {
                HasThreat = false,
                HasLeader = true,
                LeaderPosition = P(leaderDist, 0),
                LeaderDistance = leaderDist
            };
        }

        private static SurvivorPerception Threat(float dist, bool canSee = true)
        {
            return new SurvivorPerception
            {
                HasThreat = true,
                ThreatPosition = P(dist, 0),
                ThreatDistance = dist,
                CanSeeThreat = canSee,
                HasLeader = true,
                LeaderPosition = P(-10, 0),
                LeaderDistance = 10f
            };
        }

        [Fact]
        public void FollowerStartsFollowingLeader()
        {
            var ai = new SurvivorAI(new SurvivorAIConfig());
            var s = Survivor(SurvivorType.Civilian, SurvivorFaction.Friendly);
            s.IsFollower = true;
            ai.Update(s, CalmLeader(), 100);
            Assert.Equal(SurvivorState.Follow, s.State);
        }

        [Fact]
        public void HoldStaysPassiveUnderThreat()
        {
            var ai = new SurvivorAI(new SurvivorAIConfig());
            var s = Survivor(SurvivorType.Civilian, SurvivorFaction.Friendly);
            s.IsFollower = true;
            s.HoldPosition = true;
            s.State = SurvivorState.Hold;
            ai.Update(s, Threat(20f), 100);
            Assert.Equal(SurvivorState.Hold, s.State);
        }

        [Fact]
        public void HoldFleesPointBlankThreat()
        {
            var ai = new SurvivorAI(new SurvivorAIConfig());
            var s = Survivor(SurvivorType.Civilian, SurvivorFaction.Friendly);
            s.IsFollower = true;
            s.HoldPosition = true;
            s.State = SurvivorState.Hold;
            ai.Update(s, Threat(1f), 100);
            Assert.Equal(SurvivorState.Flee, s.State);
        }

        [Fact]
        public void LeashedGuardBreaksCombatFarFromPost()
        {
            var ai = new SurvivorAI(new SurvivorAIConfig());
            var s = Survivor(SurvivorType.Military, SurvivorFaction.Hostile);
            s.State = SurvivorState.Combat;
            s.Position = P(100, 0);
            s.GuardPoint = P(0, 0);
            s.LeashRadius = 40f;
            ai.Update(s, Threat(10f), 100);
            Assert.Equal(SurvivorState.Guard, s.State);
        }

        [Fact]
        public void LeashedGuardKeepsFightingNearPost()
        {
            var ai = new SurvivorAI(new SurvivorAIConfig());
            var s = Survivor(SurvivorType.Military, SurvivorFaction.Hostile);
            s.State = SurvivorState.Combat;
            s.Position = P(10, 0);
            s.GuardPoint = P(0, 0);
            s.LeashRadius = 40f;
            ai.Update(s, Threat(10f), 100);
            Assert.Equal(SurvivorState.Combat, s.State);
        }

        [Fact]
        public void UnleashedGuardKeepsChasingFar()
        {
            var ai = new SurvivorAI(new SurvivorAIConfig());
            var s = Survivor(SurvivorType.Military, SurvivorFaction.Hostile);
            s.State = SurvivorState.Combat;
            s.Position = P(100, 0);
            s.GuardPoint = P(0, 0);
            s.LeashRadius = 0f;
            ai.Update(s, Threat(10f), 100);
            Assert.Equal(SurvivorState.Combat, s.State);
        }

        [Fact]
        public void OrderedGuardKeepsPostWithLeaderNear()
        {
            var ai = new SurvivorAI(new SurvivorAIConfig());
            var s = Survivor(SurvivorType.Civilian, SurvivorFaction.Friendly);
            s.IsFollower = true;
            s.HoldPosition = true;
            s.State = SurvivorState.Guard;
            ai.Update(s, CalmLeader(), 100);
            Assert.Equal(SurvivorState.Guard, s.State);
        }

        [Fact]
        public void FollowEngagesVisibleThreat()
        {
            var ai = new SurvivorAI(new SurvivorAIConfig());
            var s = Survivor(SurvivorType.Civilian, SurvivorFaction.Friendly);
            s.IsFollower = true;
            s.State = SurvivorState.Follow;
            ai.Update(s, Threat(10f), 100);
            Assert.Equal(SurvivorState.Combat, s.State);
        }

        [Fact]
        public void CombatReturnsToFollowWhenThreatLost()
        {
            var ai = new SurvivorAI(new SurvivorAIConfig());
            var s = Survivor(SurvivorType.Civilian, SurvivorFaction.Friendly);
            s.IsFollower = true;
            s.State = SurvivorState.Combat;
            ai.Update(s, CalmLeader(), 100);
            Assert.Equal(SurvivorState.Follow, s.State);
        }

        [Fact]
        public void FleesOnLowHealth()
        {
            var ai = new SurvivorAI(new SurvivorAIConfig());
            var s = Survivor(SurvivorType.Civilian, SurvivorFaction.Friendly);
            s.IsFollower = true;
            s.State = SurvivorState.Follow;
            s.Health = 10;
            ai.Update(s, Threat(10f), 100);
            Assert.Equal(SurvivorState.Flee, s.State);
        }

        [Fact]
        public void BanditGuardAttacksButCivilianGuardDoesNot()
        {
            var ai = new SurvivorAI(new SurvivorAIConfig());
            var bandit = Survivor(SurvivorType.Bandit, SurvivorFaction.Hostile);
            bandit.State = SurvivorState.Guard;
            ai.Update(bandit, Threat(10f), 100);
            Assert.Equal(SurvivorState.Combat, bandit.State);

            var ai2 = new SurvivorAI(new SurvivorAIConfig());
            var civ = Survivor(SurvivorType.Civilian, SurvivorFaction.Neutral);
            civ.State = SurvivorState.Guard;
            ai2.Update(civ, Threat(10f), 100);
            Assert.Equal(SurvivorState.Guard, civ.State);
        }

        [Fact]
        public void RecruitRespectsCapAndFaction()
        {
            Assert.True(SurvivorPolicy.ShouldRecruit(0, 8, SurvivorFaction.Friendly, false));
            Assert.True(SurvivorPolicy.ShouldRecruit(7, 8, SurvivorFaction.Neutral, false));
            Assert.False(SurvivorPolicy.ShouldRecruit(8, 8, SurvivorFaction.Friendly, false));
            Assert.False(SurvivorPolicy.ShouldRecruit(0, 8, SurvivorFaction.Hostile, false));
            Assert.False(SurvivorPolicy.ShouldRecruit(0, 8, SurvivorFaction.Friendly, true));
        }

        [Fact]
        public void TraderPriceCheck()
        {
            Assert.True(SurvivorPolicy.CanAfford(10, 5));
            Assert.True(SurvivorPolicy.CanAfford(5, 5));
            Assert.False(SurvivorPolicy.CanAfford(4, 5));
        }

        [Fact]
        public void PatrollerEngagesVisibleThreat()
        {
            var ai = new SurvivorAI(new SurvivorAIConfig());
            var s = Survivor(SurvivorType.Bandit, SurvivorFaction.Hostile);
            s.IsPatroller = true;
            s.State = SurvivorState.Patrol;
            ai.Update(s, Threat(20f), 100);
            Assert.Equal(SurvivorState.Combat, s.State);
        }

        [Fact]
        public void PatrollerKeepsPatrollingWhenCalm()
        {
            var ai = new SurvivorAI(new SurvivorAIConfig());
            var s = Survivor(SurvivorType.Bandit, SurvivorFaction.Hostile);
            s.IsPatroller = true;
            s.State = SurvivorState.Patrol;
            ai.Update(s, CalmLeader(), 100);
            Assert.Equal(SurvivorState.Patrol, s.State);
        }

        [Fact]
        public void PatrollerReturnsToPatrolAfterFight()
        {
            var ai = new SurvivorAI(new SurvivorAIConfig());
            var s = Survivor(SurvivorType.Bandit, SurvivorFaction.Hostile);
            s.IsPatroller = true;
            s.State = SurvivorState.Combat;
            ai.Update(s, CalmLeader(), 100);
            Assert.Equal(SurvivorState.Patrol, s.State);
        }
    }
}
