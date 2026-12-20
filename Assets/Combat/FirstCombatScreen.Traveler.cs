using System.Collections;
using UnityEngine;

namespace CoinToss
{
    public sealed partial class FirstCombatScreen
    {
        private const float CoinMotionSpeed = 2.25f;

        private Animator travelerAnimator;
        private float travelerSpeed = 1f;
        private bool HasTraveler => travelerAnimator && travelerAnimator.isActiveAndEnabled &&
            travelerAnimator.runtimeAnimatorController;
        private bool CanPlayMotions => HasTraveler || paperIdle != null;

        private void StartTravelerIdle()
        {
            if (!travelerAnimator || !travelerAnimator.runtimeAnimatorController) return;

            travelerAnimator.enabled = true;
            travelerAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            travelerAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
            SetTravelerSpeed(1f);
            // A retry reuses the actor from the death pose.
            travelerAnimator.Rebind();
            travelerAnimator.Play("Base Layer.Idle", 0, 0f);
            travelerImage.tintColor = Color.white;
        }

        private void SetTravelerSpeed(float speed)
        {
            travelerSpeed = speed;
            if (HasTraveler) travelerAnimator.speed = popupOpen ? 0f : speed;
        }

        private void TriggerTraveler(string motion, float speed = 1f)
        {
            if (paperIdle?.TryStartMotion(motion) == true)
            {
                ShowPortrait(paperIdle.Output);
                return;
            }
            // Both defensive poses are exclusive to the paper portrait.
            if (!HasTraveler || motion == "Guard" || motion == "Block") return;
            SetTravelerSpeed(speed);
            travelerAnimator.SetTrigger(motion);
        }

        private IEnumerator PlayCoinMotion(CoinEffect effect, int targetSlot, System.Action onImpact)
        {
            while (popupOpen) yield return null;
            if (!CanPlayMotions)
            {
                onImpact();
                yield return WaitBattleSeconds(.35f);
                yield break;
            }
            switch (effect)
            {
                case CoinEffect.Attack:
                case CoinEffect.Drain:
                    if (attackEffects != null && paperIdle != null)
                    {
                        yield return PlayPaperStrike(effect == CoinEffect.Drain, targetSlot, onImpact);
                        break;
                    }
                    TriggerTraveler("Attack", CoinMotionSpeed);
                    yield return WaitBattleSeconds(TravelerAttackEffects.Contact);
                    onImpact();
                    if (effect == CoinEffect.Drain)
                    {
                        yield return WaitBattleSeconds(.19f - TravelerAttackEffects.Contact);
                        yield return PulseTraveler(new Color(.95f, .48f, .83f), .30f);
                    }
                    else yield return WaitBattleSeconds(.49f - TravelerAttackEffects.Contact);
                    break;
                case CoinEffect.Guard:
                    TriggerTraveler("Guard");
                    onImpact();
                    yield return PulseTraveler(new Color(.55f, .83f, 1f), .23f);
                    break;
                case CoinEffect.Heal:
                    TriggerTraveler("Heal", CoinMotionSpeed);
                    yield return WaitBattleSeconds(.10f);
                    onImpact();
                    yield return PulseTraveler(new Color(.50f, 1f, .72f), .35f);
                    break;
            }
            EndPaperMotion();
            SetTravelerSpeed(1f);
        }

        private IEnumerator PlayPaperStrike(bool drain, int targetSlot, System.Action onImpact)
        {
            attackEffects.Begin(paperIdle, drain, enemyViews[targetSlot - 1].Portrait);
            bool swung = false;
            for (float t = 0f; t < .49f;)
            {
                if (!popupOpen)
                {
                    if (!swung && t >= .05f)
                    {
                        TriggerTraveler("Attack", CoinMotionSpeed);
                        swung = true;
                    }
                    attackEffects.Draw(paperIdle, t);
                    if (t >= TravelerAttackEffects.Contact && onImpact != null)
                    {
                        onImpact();
                        onImpact = null;
                    }
                    if (drain && t >= .19f)
                    {
                        float pulse = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.19f, .49f, t));
                        travelerImage.tintColor = Color.Lerp(Color.white, new Color(.95f, .48f, .83f), pulse);
                    }
                }
                yield return null;
                if (popupOpen) continue;
                // Always display the contact frame, even if an expensive frame crossed it.
                float next = t + Time.unscaledDeltaTime;
                t = t < TravelerAttackEffects.Contact ? Mathf.Min(next, TravelerAttackEffects.Contact) : next;
            }
            travelerImage.tintColor = Color.white;
        }

        private void EndPaperMotion()
        {
            attackEffects?.Reset();
            if (paperIdle?.HasMotion == true) ShowPaperIdle();
        }

        private IEnumerator PulseTraveler(Color tint, float duration)
        {
            for (float t = 0; t < 1f;)
            {
                travelerImage.tintColor = Color.Lerp(Color.white, tint, Mathf.Sin(t * Mathf.PI));
                yield return null;
                if (!popupOpen) t += Time.unscaledDeltaTime / duration;
            }
            travelerImage.tintColor = Color.white;
        }

    }
}
