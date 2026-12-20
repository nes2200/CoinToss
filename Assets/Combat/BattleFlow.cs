using System;

namespace CoinToss
{
    // Keep progress at impact boundaries, independent of the lifetime of the UI coroutines.
    internal sealed class BattleFlow
    {
        public CoinBattle Battle { get; }
        public TurnSelection Selection { get; }
        public TossResult[] Results { get; private set; }
        public int AppliedCount { get; private set; }
        public int NextEnemyIndex { get; private set; }
        public bool EnemyTurnEnded { get; private set; }

        public BattleFlow(RunState run)
        {
            Battle = run.CreateBattle();
            Selection = new TurnSelection(Battle, run.Character);
        }

        public void BeginTurn()
        {
            Battle.Deal();
            Selection.Reset();
            Results = null;
            AppliedCount = NextEnemyIndex = 0;
            EnemyTurnEnded = false;
        }

        public void Commit()
        {
            Results = Selection.Commit();
        }

        public string ApplyCoin(int index)
        {
            if (index != AppliedCount || Battle.Finished)
                throw new InvalidOperationException("동전 효과 적용 순서가 잘못되었습니다.");
            string change = Battle.Apply(Results[index]);
            AppliedCount++;
            return change;
        }

        public CoinBattle.Enemy NextEnemy
        {
            get
            {
                while (NextEnemyIndex < Battle.Enemies.Count && Battle.Enemies[NextEnemyIndex].Health == 0)
                    NextEnemyIndex++;
                return NextEnemyIndex < Battle.Enemies.Count ? Battle.Enemies[NextEnemyIndex] : null;
            }
        }

        public string ApplyEnemy(CoinBattle.Enemy enemy, out int damage)
        {
            if (enemy != NextEnemy || EnemyTurnEnded)
                throw new InvalidOperationException("적 행동 순서가 잘못되었습니다.");
            string change = Battle.ResolveEnemyAction(enemy, out damage);
            NextEnemyIndex++;
            return change;
        }

        public string EndEnemyTurn()
        {
            if (EnemyTurnEnded) return null;
            EnemyTurnEnded = true;
            return Battle.EndEnemyTurn();
        }
    }
}
