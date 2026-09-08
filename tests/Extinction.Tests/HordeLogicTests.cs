using Extinction.Core;
using Extinction.Horde;
using Extinction.Noise;
using Xunit;

namespace Extinction.Tests
{
    public class HordeLogicTests
    {
        private static WorldPosition P(float x, float y, float z = 0f)
        {
            return new WorldPosition(x, y, z);
        }

        private static HordeConfig Config(int minMembers = 6, long graceMs = 0)
        {
            return new HordeConfig
            {
                MinMembers = minMembers,
                MigrationSpeed = 2f,
                MigrationRange = 120f,
                DispersalProximity = 12f,
                DispersalGraceMs = graceMs
            };
        }

        private static Extinction.Horde.Horde CreateHorde(HordeState state, WorldPosition center, int aliveMembers)
        {
            var horde = new Extinction.Horde.Horde(1, center, createdMs: 0) { State = state };
            for (var i = 0; i < aliveMembers; i++)
            {
                horde.MemberIds.Add(i);
            }

            return horde;
        }

        private static HordeInputs Inputs(
            long nowMs,
            bool anyEngaged = false,
            NoiseEvent? heardNoise = null,
            double wanderRoll = 0.5,
            double migrateRoll = 0.9)
        {
            return new HordeInputs
            {
                NowMs = nowMs,
                AnyMemberEngaged = anyEngaged,
                AliveMemberCount = 6,
                HeardNoise = heardNoise,
                WanderRoll = wanderRoll,
                MigrateRoll = migrateRoll
            };
        }

        [Fact]
        public void DormantStaysInactive()
        {
            var horde = CreateHorde(HordeState.Dormant, P(0, 0), aliveMembers: 0);
            var inputs = Inputs(nowMs: 100);

            var action = HordeLogic.Update(horde, Config(), ref inputs);

            Assert.Equal(HordeAction.None, action);
            Assert.Equal(HordeState.Dormant, horde.State);
        }

        [Fact]
        public void DormantNeverDissolves()
        {
            var horde = CreateHorde(HordeState.Dormant, P(0, 0), aliveMembers: 0);
            var inputs = new HordeInputs { NowMs = 100, AliveMemberCount = 0 };

            Assert.Equal(HordeAction.None, HordeLogic.Update(horde, Config(), ref inputs));
        }

        [Fact]
        public void BelowMinMembersDissolves()
        {
            var horde = CreateHorde(HordeState.Roaming, P(0, 0), aliveMembers: 3);
            horde.Destination = P(100, 0);
            var inputs = new HordeInputs { NowMs = 100, AliveMemberCount = 3 };

            Assert.Equal(HordeAction.Dissolve, HordeLogic.Update(horde, Config(minMembers: 6), ref inputs));
        }

        [Fact]
        public void RoamingEscalatesToAttackingWhenEngaged()
        {
            var horde = CreateHorde(HordeState.Roaming, P(0, 0), aliveMembers: 6);
            var inputs = Inputs(nowMs: 100, anyEngaged: true);
            var action = HordeLogic.Update(horde, Config(), ref inputs);

            Assert.Equal(HordeAction.None, action);
            Assert.Equal(HordeState.Attacking, horde.State);
        }

        [Fact]
        public void RoamingInvestigatesOnHeardNoise()
        {
            var horde = CreateHorde(HordeState.Roaming, P(0, 0), aliveMembers: 6);
            var noise = new NoiseEvent(NoiseType.Gunshot, P(80, 0), 90f, 100);
            var inputs = Inputs(nowMs: 100, heardNoise: noise);

            HordeLogic.Update(horde, Config(), ref inputs);

            Assert.Equal(HordeState.Investigating, horde.State);
            Assert.Equal(P(80, 0), horde.Destination);
        }

        [Fact]
        public void InvestigatingReturnsToRoamingWhenArrived()
        {
            var horde = CreateHorde(HordeState.Investigating, P(0, 0), aliveMembers: 6);
            horde.Destination = P(0, 0);
            var inputs = Inputs(nowMs: 100);

            HordeLogic.Update(horde, Config(), ref inputs);

            Assert.Equal(HordeState.Roaming, horde.State);
            Assert.Null(horde.Destination);
        }

        [Fact]
        public void MigratingArrivalDisperses()
        {
            var horde = CreateHorde(HordeState.Migrating, P(0, 0), aliveMembers: 6);
            horde.Destination = P(0, 0);
            var inputs = Inputs(nowMs: 100);

            var action = HordeLogic.Update(horde, Config(), ref inputs);

            Assert.Equal(HordeAction.Dissolve, action);
            Assert.Equal(HordeState.Dispersing, horde.State);
        }

        [Fact]
        public void MigratingMovesTowardDestination()
        {
            var horde = CreateHorde(HordeState.Migrating, P(0, 0), aliveMembers: 6);
            horde.Destination = P(100, 0);

            var first = Inputs(nowMs: 1000);
            HordeLogic.Update(horde, Config(), ref first);
            Assert.Equal(P(0, 0), horde.Center);

            var second = Inputs(nowMs: 2000);
            HordeLogic.Update(horde, Config(), ref second);

            Assert.InRange(horde.Center.X, 1.9f, 2.1f);
            Assert.Equal(HordeState.Migrating, horde.State);
        }

        [Fact]
        public void MigratingKeepsMovingUntilArrival()
        {
            var horde = CreateHorde(HordeState.Migrating, P(0, 0), aliveMembers: 6);
            horde.Destination = P(10, 0);
            var config = Config();

            var now = 1000L;
            var inputs = new HordeInputs { NowMs = now, AliveMemberCount = 6 };
            HordeLogic.Update(horde, config, ref inputs);

            now += 5000;
            inputs.NowMs = now;
            HordeLogic.Update(horde, config, ref inputs);

            Assert.Equal(HordeState.Dispersing, horde.State);
        }

        [Fact]
        public void AttackingResumesRoamingWhenNoLongerEngaged()
        {
            var horde = CreateHorde(HordeState.Attacking, P(0, 0), aliveMembers: 6);
            var inputs = Inputs(nowMs: 100, anyEngaged: false);

            HordeLogic.Update(horde, Config(), ref inputs);

            Assert.Equal(HordeState.Roaming, horde.State);
            Assert.Null(horde.Destination);
        }

        [Fact]
        public void AttackingStaysWhileEngaged()
        {
            var horde = CreateHorde(HordeState.Attacking, P(0, 0), aliveMembers: 6);
            var inputs = Inputs(nowMs: 100, anyEngaged: true);

            HordeLogic.Update(horde, Config(), ref inputs);

            Assert.Equal(HordeState.Attacking, horde.State);
        }

        [Fact]
        public void RoamingPicksAWanderDestination()
        {
            var horde = CreateHorde(HordeState.Roaming, P(0, 0), aliveMembers: 6);
            var inputs = Inputs(nowMs: 100, wanderRoll: 0.3, migrateRoll: 0.9);

            HordeLogic.Update(horde, Config(), ref inputs);

            Assert.Equal(HordeState.Roaming, horde.State);
            Assert.NotNull(horde.Destination);
        }

        [Fact]
        public void RoamingMigratesWhenRolled()
        {
            var horde = CreateHorde(HordeState.Roaming, P(0, 0), aliveMembers: 6);
            var inputs = Inputs(nowMs: 100, wanderRoll: 0.3, migrateRoll: 0.01);

            HordeLogic.Update(horde, Config(), ref inputs);

            Assert.Equal(HordeState.Migrating, horde.State);
            Assert.NotNull(horde.Destination);
        }

[Fact]
        public void RoamingMovesTowardThePlayer()
        {
            var horde = CreateHorde(HordeState.Roaming, P(100, 0), aliveMembers: 6);
            var inputs = Inputs(nowMs: 1000, wanderRoll: 0.3, migrateRoll: 0.9);
            inputs.PlayerPosition = P(0, 0);

            var first = HordeLogic.Update(horde, Config(), ref inputs);
            Assert.Equal(HordeAction.None, first);
            Assert.NotNull(horde.Destination);

            var destination = horde.Destination.Value;
            Assert.InRange(destination.X, -30f, 30f);
            Assert.InRange(destination.Y, -30f, 30f);

            var startX = horde.Center.X;
            var inputs2 = inputs;
            inputs2.NowMs = 5000;
            HordeLogic.Update(horde, Config(), ref inputs2);

            Assert.Equal(HordeState.Roaming, horde.State);
            Assert.True(horde.Center.X < startX, "center must advance toward the player-side destination");
        }

        [Fact]
        public void BelowMinMembersDoesNotDissolveDuringGrace()
        {
            var horde = new Extinction.Horde.Horde(1, P(0, 0), createdMs: 0) { State = HordeState.Roaming };
            horde.MemberIds.Add(1);
            var config = Config(minMembers: 6, graceMs: 60000);
            var inputs = new HordeInputs { NowMs = 10000, AliveMemberCount = 3 };
            Assert.Equal(HordeAction.None, HordeLogic.Update(horde, config, ref inputs));
        }

        [Fact]
        public void BelowMinMembersDissolvesAfterGrace()
        {
            var horde = new Extinction.Horde.Horde(1, P(0, 0), createdMs: 0) { State = HordeState.Roaming };
            horde.MemberIds.Add(1);
            var config = Config(minMembers: 6, graceMs: 60000);
            var inputs = new HordeInputs { NowMs = 70000, AliveMemberCount = 3 };
            Assert.Equal(HordeAction.Dissolve, HordeLogic.Update(horde, config, ref inputs));
        }
    }
}