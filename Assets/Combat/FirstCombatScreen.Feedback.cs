using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace CoinToss
{
    public sealed partial class FirstCombatScreen
    {
        private VisualElement feedbackLayer;
        private Image blockSpark;
        private static readonly Color EnemyDamageColor = new Color32(255, 215, 91, 255);
        private static readonly Color PlayerDamageColor = new Color32(255, 101, 93, 255);
        private static readonly Color HealColor = new Color32(112, 245, 160, 255);
        private static readonly Color GuardColor = new Color32(120, 207, 255, 255);

        private void ResetCombatFeedback()
        {
            feedbackLayer?.Clear();
            blockSpark?.RemoveFromHierarchy();
            if (playerPortrait != null) playerPortrait.style.translate = StyleKeyword.Null;
            foreach (var view in enemyViews)
                if (view != null) view.Portrait.style.translate = StyleKeyword.Null;
        }

        private void ShowCoinChanges(int healthBefore, int guardBefore, int[] enemyHealthBefore)
        {
            foreach (var enemy in battle.Enemies)
            {
                int index = enemy.Slot - 1;
                int damage = enemyHealthBefore[index] - enemy.Health;
                if (damage > 0)
                    StartCoroutine(FloatText(enemyViews[index].Portrait, $"-{damage}", EnemyDamageColor));
            }

            int healed = battle.Health - healthBefore;
            int guarded = battle.Guard - guardBefore;
            if (healed > 0)
                StartCoroutine(FloatText(playerPortrait, $"+{healed}", HealColor, guarded > 0 ? -34f : 0f));
            if (guarded > 0)
                StartCoroutine(FloatText(playerPortrait, $"+{guarded}", GuardColor, healed > 0 ? 34f : 0f));
        }

        private IEnumerator FloatText(VisualElement target, string value, Color color, float offset = 0f)
        {
            // Capture the impact location before recoil or a lethal hit hides the portrait.
            Rect bounds = target.worldBound;
            Vector2 origin = feedbackLayer.WorldToLocal(new Vector2(bounds.center.x, bounds.yMin));
            var label = new Label(value) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("combat-number");
            label.style.color = color;
            label.style.left = origin.x + offset;
            feedbackLayer.Add(label);

            for (float t = 0f; t < .8f;)
            {
                float size = t < .10f ? Mathf.Lerp(.8f, 1.22f, t / .10f)
                    : Mathf.Lerp(1.22f, 1f, (t - .10f) / .12f);
                label.style.scale = new Scale(new Vector3(size, size, 1f));
                label.style.top = Mathf.Max(80f, origin.y) - 45f * t / .8f;
                label.style.opacity = 1f - Mathf.InverseLerp(.5f, .8f, t);
                yield return null;
                if (!popupOpen) t += Time.unscaledDeltaTime;
            }
            label.RemoveFromHierarchy();
        }

        private IEnumerator PlayEnemyTurn()
        {
            if (flow.EnemyTurnEnded) yield break;
            int attackers = 0;
            for (int i = flow.NextEnemyIndex; i < battle.Enemies.Count; i++)
                if (battle.Enemies[i].Health > 0 && battle.Enemies[i].Attack > 0) attackers++;

            int strike = 0;
            while (!battle.Finished && flow.NextEnemy is CoinBattle.Enemy enemy)
            {
                if (enemy.Attack == 0)
                {
                    LogBattleEvent(flow.ApplyEnemy(enemy, out _));
                    continue;
                }

                strike++;
                float offset = attackers == 1 ? 0f : (strike % 2 == 1 ? -48f : 48f);
                yield return PlayEnemyAttack(enemy, strike < attackers, offset);
            }

            string carry = flow.EndEnemyTurn();
            if (carry != null) LogBattleEvent(carry);
            DrawVitals();
            if (attackers == 0) yield return WaitBattleSeconds(.85f);
        }

        private IEnumerator PlayEnemyAttack(CoinBattle.Enemy enemy, bool hasNext, float textOffset)
        {
            var portrait = enemyViews[enemy.Slot - 1].Portrait;
            // Earlier attackers may have spent some or all of this turn's guard.
            bool brace = battle.Guard >= enemy.Attack && paperIdle != null;
            if (brace) TriggerTraveler("Guard");
            yield return MoveAttacker(portrait, 0f, 12f, .15f);
            if (brace) TriggerTraveler("Block");
            yield return MoveAttacker(portrait, 12f, -55f, .12f);

            LogBattleEvent(flow.ApplyEnemy(enemy, out int damage));
            DrawVitals();
            StartCoroutine(FloatText(playerPortrait, damage > 0 ? $"-{damage}" : "방어!",
                damage > 0 ? PlayerDamageColor : GuardColor, textOffset));
            bool defeated = battle.Health == 0;
            bool blocked = brace && damage == 0;
            if (CanPlayMotions)
            {
                if (defeated) TriggerTraveler("Death", 1.2f);
                else if (blocked) StartCoroutine(BlockImpact());
                else if (damage > 0) TriggerTraveler("Hit");
            }

            // Overlap only the retreat with the next wind-up. Impacts stay sequential.
            yield return WaitBattleSeconds(.08f);
            if (hasNext && !defeated)
            {
                StartCoroutine(ReturnAttacker(portrait));
                yield return WaitBattleSeconds(.10f);
            }
            else
            {
                yield return ReturnAttacker(portrait);
                if (blocked) TriggerTraveler("Guard");
                yield return WaitBattleSeconds(defeated ? 1.27f : .37f);
            }
            if (CanPlayMotions)
            {
                if (!defeated) EndPaperMotion();
                SetTravelerSpeed(1f);
            }
        }

        private IEnumerator ReturnAttacker(VisualElement portrait)
        {
            yield return MoveAttacker(portrait, -55f, 0f, .25f);
            portrait.style.translate = StyleKeyword.Null;
        }

        private IEnumerator BlockImpact()
        {
            float height = paperIdle.StandingPixels(playerPortrait.contentRect);
            blockSpark ??= new Image
            {
                image = Resources.Load<Texture2D>("TravelerFX/Impact"),
                tintColor = GuardColor,
                pickingMode = PickingMode.Ignore
            };
            var spark = blockSpark;
            spark.style.position = Position.Absolute;
            spark.style.width = spark.style.height = height * .38f;
            // Center the spark on the cane beyond the front hand or on the raised blade.
            bool trickster = paperIdle.Character == RunCharacter.Trickster;
            spark.style.left = playerPortrait.contentRect.center.x + (trickster ? .11f : -.14f) * height;
            spark.style.bottom = (trickster ? .53f : .64f) * height;
            playerPortrait.Add(spark);
            for (float t = 0f; t < .30f;)
            {
                float recoil = Mathf.SmoothStep(0f, 1f, t / .08f)
                    * Mathf.SmoothStep(1f, 0f, (t - .12f) / .18f);
                playerPortrait.style.translate = new Translate(-.055f * height * recoil, 0f, 0f);
                spark.style.opacity = 1f - Mathf.InverseLerp(.05f, .18f, t);
                yield return null;
                if (!popupOpen) t += Time.unscaledDeltaTime;
            }
            spark.RemoveFromHierarchy();
            playerPortrait.style.translate = StyleKeyword.Null;
        }

        private IEnumerator MoveAttacker(VisualElement portrait, float from, float to, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                yield return null;
                if (popupOpen) continue;
                elapsed += Time.unscaledDeltaTime;
                float x = Mathf.SmoothStep(from, to, elapsed / duration);
                portrait.style.translate = new Translate(x, 0f, 0f);
            }
        }
    }
}
