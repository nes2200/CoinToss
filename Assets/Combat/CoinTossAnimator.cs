using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CoinToss
{
    internal sealed class CoinTossAnimator
    {
        private readonly IReadOnlyList<CoinCard> cards;
        private readonly VisualElement flightLayer;
        private readonly AudioSource sfxSource;
        private readonly AudioClip coinFlipSound, coinLandingSound;
        private readonly Action<int, CopperCoinView> startEdgeLight;
        private readonly Func<bool> paused;
        public int Landed { get; private set; }

        public CoinTossAnimator(IReadOnlyList<CoinCard> cards, VisualElement layer, AudioSource source,
            AudioClip flip, AudioClip landing, Action<int, CopperCoinView> edgeLight, Func<bool> paused)
        {
            this.cards = cards;
            flightLayer = layer;
            sfxSource = source;
            coinFlipSound = flip;
            coinLandingSound = landing;
            startEdgeLight = edgeLight;
            this.paused = paused;
        }

        public IEnumerator Play(TossResult[] results, int first, float interval, Func<bool> finished)
        {
            Landed = first;
            var flying = new CoinDisc[results.Length];
            var starts = new Vector2[results.Length];
            void LaunchCoin(int i)
            {
                if (sfxSource != null && coinFlipSound != null)
                    sfxSource.PlayOneShot(coinFlipSound);

                int slot = results[i].Slot;
                if (cards[slot].Model)
                {
                    cards[slot].Model.BeginToss();
                    cards[slot].Button.AddToClassList("in-flight");
                    return;
                }
                var seal = cards[slot].Disc;
                starts[i] = flightLayer.WorldToLocal(seal.worldBound.min);
                var disc = new CoinDisc(results[i].Coin);
                disc.SetFate(cards[slot].FixedFace);
                disc.AddToClassList("flying");
                disc.style.width = seal.layout.width;
                disc.style.height = seal.layout.height;
                flightLayer.Add(disc);
                flying[i] = disc;
                flying[i].style.left = starts[i].x;
                flying[i].style.top = starts[i].y;
                seal.style.visibility = Visibility.Hidden;
            }

            float elapsed = 0f;
            int launched = first;
            void LaunchDueCoins()
            {
                while (launched < results.Length && elapsed >= interval * (launched - first))
                {
                    LaunchCoin(launched);
                    launched++;
                }
            }
            LaunchDueCoins();

            while (Landed < results.Length && !finished())
            {
                yield return null;
                if (paused()) continue;
                elapsed += Time.unscaledDeltaTime;
                LaunchDueCoins();
                for (int i = Landed; i < launched && !finished(); i++)
                {
                    // Leave time for the first hit to end combat before revealing a second face.
                    float launchTime = interval * (i - first);
                    float landingTime = .64f + .80f * (i - first);
                    float t = Mathf.Clamp01((elapsed - launchTime) / (landingTime - launchTime));
                    var card = cards[results[i].Slot];
                    float arc = 4f * t * (1f - t);
                    float height = 110f + 20f * i;
                    if (card.Model)
                    {
                        card.Lift = height * arc;
                        float yaw = card.Yaw + 16f * arc;
                        float turn = (720f + 720f * i) * t;
                        float settle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.68f, 1f, t));
                        if (results[i].Standing)
                        {
                            yaw += CopperCoinView.EdgeYaw * settle;
                            turn += 90f * settle;
                            card.Model.EdgeRise = settle;
                        }
                        else if (results[i].Side == Landing.Tails) turn += 180f * settle;
                        card.Model.Turn(yaw, turn);
                    }
                    else
                    {
                        flying[i].style.top = starts[i].y - arc * Mathf.Min(starts[i].y - 8f, height);
                        float spin = Mathf.Abs(Mathf.Cos(t * Mathf.PI * 4f));
                        flying[i].style.scale = new Scale(new Vector3(1f, Mathf.Max(.12f, spin), 1f));
                    }
                    if (t < 1f) continue;
                    if (sfxSource != null && coinLandingSound != null)
                        sfxSource.PlayOneShot(coinLandingSound);

                    flying[i]?.RemoveFromHierarchy();
                    card.Button.RemoveFromClassList("in-flight");
                    if (card.Disc != null) card.Disc.style.visibility = Visibility.Visible;
                    Reveal(results[i], i + 1);
                    Landed++;
                }
            }
            flightLayer.Clear();
            for (int i = Landed; i < results.Length; i++)
            {
                // An earlier hit ended the fight. Do not reveal any unused result.
                var card = cards[results[i].Slot];
                card.Lift = 0f;
                if (card.Model) card.Model.Place(card.Yaw);
                card.Button.RemoveFromClassList("in-flight");
                if (card.Disc != null) card.Disc.style.visibility = Visibility.Visible;
            }
        }

        public void Reveal(TossResult toss, int position)
        {
            CoinCard card = cards[toss.Slot];
            card.Button.AddToClassList("revealed");
            if (toss.Standing)
            {
                if (card.Model)
                {
                    card.Model.LandOnEdge(card.Yaw);
                    startEdgeLight(toss.Slot, card.Model);
                }
                // The fallback disc already shows both symbols.
                card.Button.AddToClassList("standing");
                card.Order.text = $"{position} · 양면 발동";
                return;
            }
            bool heads = toss.Side == Landing.Heads;
            if (card.Model) card.Model.Land(heads, card.Yaw);
            else card.Disc.Reveal(heads);
            string side = heads ? "앞" : "뒤";
            int power = toss.Coin.PowerFor(heads ? toss.Coin.Heads : toss.Coin.Tails);
            card.Order.text = card.Model ? $"{position} · {side} {power}" : $"{position} · {side}";
        }
    }
}
