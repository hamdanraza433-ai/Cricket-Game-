using NUnit.Framework;
using TestCricket.Core;

namespace TestCricket.Tests
{
    public class MatchEngineTests
    {
        [Test] public void SingleRotatesStrike()
        {
            var e = new MatchEngine(20);
            e.ApplyBall(new BallOutcome { Runs = 1, Symbol = "1" });
            Assert.AreEqual(1, e.Striker); Assert.AreEqual(1, e.Score);
        }
        [Test] public void WideIsNotLegalBall()
        {
            var e = new MatchEngine(20);
            e.ApplyBall(new BallOutcome { Extra = ExtraType.Wide, Symbol = "wd" });
            Assert.AreEqual(1, e.Score); Assert.AreEqual(0, e.LegalBalls);
        }
        [Test] public void OverCompletionSwapsEndsAndBowler()
        {
            var e = new MatchEngine(20);
            for (int i = 0; i < 6; i++) e.ApplyBall(new BallOutcome { Runs = 0, Symbol = "0" });
            Assert.AreEqual(1, e.OversCompleted); Assert.AreEqual(1, e.Striker);
            Assert.AreNotEqual(10, e.CurrentBowler);
            Assert.AreEqual(1, e.Bowlers[10].Maidens);
        }
        [Test] public void AllOutEndsInnings()
        {
            var e = new MatchEngine(20);
            for (int i = 0; i < 10; i++) e.ApplyBall(new BallOutcome { Wicket = true, HowOut = Dismissal.Bowled, Symbol = "W" });
            Assert.IsTrue(e.InningsOver); Assert.AreEqual(10, e.Wickets);
        }
        [Test] public void LbwDecisions()
        {
            Assert.IsTrue(DecisionEngine.Lbw(0.05f, 0.05f, 0.4f, 0.05f, 0.4f, true).Out);
            Assert.IsFalse(DecisionEngine.Lbw(0.30f, 0.05f, 0.4f, 0.05f, 0.4f, false).Out);
            Assert.IsFalse(DecisionEngine.Lbw(-0.2f, -0.4f, 0.4f, 0.0f, 0.4f, true).Out);
        }
        [Test] public void RunOutWithCompletedRuns()
        {
            var e = new MatchEngine(20);
            e.ApplyBall(new BallOutcome { Runs = 1, Wicket = true, HowOut = Dismissal.RunOut, Symbol = "1+W" });
            Assert.AreEqual(1, e.Score); Assert.AreEqual(1, e.Wickets);
            Assert.AreEqual(0, e.Bowlers[10].Wickets);
        }
        [Test] public void StumpingLegality()
        {
            Assert.IsTrue(DecisionEngine.Stumped(0.6f, false));
            Assert.IsFalse(DecisionEngine.Stumped(0.6f, true));
        }
        [Test] public void NoBallPenaltyPlusBatRuns()
        {
            var e = new MatchEngine(20);
            e.ApplyBall(new BallOutcome { Extra = ExtraType.NoBall, Runs = 2, Symbol = "nb" });
            Assert.AreEqual(3, e.Score); Assert.AreEqual(0, e.LegalBalls); Assert.AreEqual(2, e.Batters[0].Runs);
        }

        [Test] public void FollowOnAndInningsWin()
        {
            var tm = new TestMatch(); tm.Start(MatchFormat.Quick, 20, 0);
            for (int i = 0; i < 50; i++) tm.Engine.ApplyBall(new BallOutcome { Runs = 4, BoundaryFour = true, Symbol = "4" });
            tm.Engine.Declare(); tm.AfterInnings(); tm.StartNextInnings(false);
            for (int i = 0; i < 25; i++) tm.Engine.ApplyBall(new BallOutcome { Runs = 4, BoundaryFour = true, Symbol = "4" });
            for (int i = 0; i < 10; i++) tm.Engine.ApplyBall(new BallOutcome { Wicket = true, HowOut = Dismissal.Bowled, Symbol = "W" });
            Assert.IsTrue(tm.FollowOnAvailable);
            Assert.AreEqual(NextAction.FollowOnChoice, tm.AfterInnings());
            tm.StartNextInnings(true);
            Assert.AreEqual(1, tm.BattingTeam);
            for (int i = 0; i < 15; i++) tm.Engine.ApplyBall(new BallOutcome { Runs = 4, BoundaryFour = true, Symbol = "4" });
            for (int i = 0; i < 10; i++) tm.Engine.ApplyBall(new BallOutcome { Wicket = true, HowOut = Dismissal.Bowled, Symbol = "W" });
            tm.AfterInnings();
            Assert.IsTrue(tm.MatchOver); Assert.AreEqual(0, tm.Winner);
        }
        [Test] public void SessionsProgress()
        {
            var tm = new TestMatch(); tm.Start(MatchFormat.Quick, 20, 0);
            BreakKind bk = BreakKind.None;
            for (int i = 0; i < 60; i++) bk = tm.RegisterLegalBall();
            Assert.AreEqual(BreakKind.Lunch, bk);
            for (int i = 0; i < 120; i++) bk = tm.RegisterLegalBall();
            Assert.AreEqual(BreakKind.Stumps, bk); Assert.AreEqual(2, tm.Day);
        }
    }
}
