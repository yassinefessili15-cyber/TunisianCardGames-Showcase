using System.Collections.Generic;

namespace TunisianChkobba.Core
{
    public struct ChkobbaBotMove
    {
        public bool IsCapture;
        public int HandCardId;
        public int[] TableCardIds;
    }

    /// <summary>
    /// Smart Heuristic Tunisian Chkobba Bot AI.
    /// Priorities:
    /// 1. Capture El 7ayya (7♦)
    /// 2. Score a Chkobba table sweep (when not last card)
    /// 3. Capture 7s, 6s, Dinari, and maximum total cards
    /// 4. When throwing, avoid leaving a table sum <= 10 (Chkobba risk) and avoid throwing 7s or Dinari.
    /// </summary>
    public static class ChkobbaBotAI
    {
        public static bool DecideOpeningCutKeep(ChkobbaCard cutCard)
        {
            // Keep El 7ayya (7♦), any 7, Dinari 6, or high Dinari (8..10)
            if (cutCard.IsEl7ayya) return true;
            if (cutCard.IsSeven) return true;
            if (cutCard.IsDinari && (cutCard.IsSix || cutCard.Value >= 8)) return true;
            return false;
        }

        public static ChkobbaBotMove ChooseMove(ChkobbaMatchEngine engine, int seat)
        {
            var hand = engine.Hands[seat];
            if (hand == null || hand.Count == 0)
                return default;

            bool isLastCardOfRound = engine.Deck.Count == 0 && TotalCardsInAllHands(engine) == 1;

            bool foundCapture = false;
            float bestCaptureScore = float.NegativeInfinity;
            ChkobbaBotMove bestCapture = default;

            for (int h = 0; h < hand.Count; h++)
            {
                ChkobbaCard card = hand[h];
                List<List<ChkobbaCard>> legalCaptures = engine.GetLegalCaptures(card);
                for (int c = 0; c < legalCaptures.Count; c++)
                {
                    List<ChkobbaCard> subset = legalCaptures[c];
                    float score = EvaluateCapture(engine, card, subset, isLastCardOfRound);
                    if (!foundCapture || score > bestCaptureScore)
                    {
                        foundCapture = true;
                        bestCaptureScore = score;
                        int[] ids = new int[subset.Count];
                        for (int i = 0; i < subset.Count; i++) ids[i] = subset[i].Id;
                        bestCapture = new ChkobbaBotMove
                        {
                            IsCapture = true,
                            HandCardId = card.Id,
                            TableCardIds = ids
                        };
                    }
                }
            }

            if (foundCapture)
                return bestCapture;

            // No capture available -> evaluate safest throw
            float bestThrowScore = float.NegativeInfinity;
            int bestThrowCardId = hand[0].Id;

            int currentTableSum = 0;
            for (int i = 0; i < engine.TableCards.Count; i++)
                currentTableSum += engine.TableCards[i].Value;

            for (int h = 0; h < hand.Count; h++)
            {
                ChkobbaCard card = hand[h];
                float score = EvaluateThrow(card, currentTableSum, engine.TableCards.Count);
                if (score > bestThrowScore)
                {
                    bestThrowScore = score;
                    bestThrowCardId = card.Id;
                }
            }

            return new ChkobbaBotMove
            {
                IsCapture = false,
                HandCardId = bestThrowCardId,
                TableCardIds = null
            };
        }

        private static float EvaluateCapture(
            ChkobbaMatchEngine engine,
            ChkobbaCard played,
            List<ChkobbaCard> captured,
            bool isLastCardOfRound)
        {
            float score = 0f;

            // 1. El 7ayya (7♦) is top priority
            if (played.IsEl7ayya) score += 10000f;
            for (int i = 0; i < captured.Count; i++)
            {
                if (captured[i].IsEl7ayya) score += 10000f;
            }

            // 2. Chkobba table sweep (except on last card of round)
            bool clearsTable = captured.Count == engine.TableCards.Count;
            if (clearsTable && !isLastCardOfRound)
                score += 5000f;

            // 3. 7s (Bermila), 6s (Bermila tiebreaker), Dinari, and card count (Karta)
            score += CardCaptureValue(played);
            for (int i = 0; i < captured.Count; i++)
                score += CardCaptureValue(captured[i]);

            // Bonus for multi-card capture volume
            score += captured.Count * 35f;

            // Slight penalty if remaining table after capture sums <= 10 (gives next player Chkobba chance)
            if (!clearsTable && !isLastCardOfRound)
            {
                int remSum = 0;
                for (int i = 0; i < engine.TableCards.Count; i++)
                {
                    ChkobbaCard tc = engine.TableCards[i];
                    bool taken = false;
                    for (int k = 0; k < captured.Count; k++)
                        if (captured[k].Id == tc.Id) { taken = true; break; }
                    if (!taken) remSum += tc.Value;
                }
                if (remSum > 0 && remSum <= 10)
                    score -= 180f;
            }

            return score;
        }

        private static float CardCaptureValue(ChkobbaCard c)
        {
            float v = 30f; // Karta contribution
            if (c.IsSeven) v += 420f;
            else if (c.IsSix) v += 190f;
            if (c.IsDinari) v += 160f;
            return v;
        }

        private static float EvaluateThrow(ChkobbaCard card, int currentTableSum, int tableCount)
        {
            float score = 0f;
            int newSum = currentTableSum + card.Value;

            // Strongly avoid leaving total table sum <= 10 (hands opponent an easy Chkobba)
            if (newSum <= 10)
                score -= 600f;
            else if (newSum >= 12)
                score += 120f;

            // Never throw El 7ayya if anything else exists
            if (card.IsEl7ayya) score -= 2500f;
            else if (card.IsSeven) score -= 500f;
            else if (card.IsSix) score -= 200f;

            // Avoid giving away Dinari
            if (card.IsDinari) score -= 180f;

            // Prefer throwing high non-scoring face cards (10, 9, 8) when table sum > 10, or low 1..3 if safe
            if (card.Value >= 8 && !card.IsDinari) score += 45f;
            if (card.Value <= 3 && newSum > 10 && !card.IsDinari) score += 30f;

            // Avoid throwing onto an empty table with a card <= 10 (unavoidable, but minimize value loss)
            if (tableCount == 0)
                score -= card.Value * 2f;

            return score;
        }

        private static int TotalCardsInAllHands(ChkobbaMatchEngine engine)
        {
            int sum = 0;
            for (int s = 0; s < engine.SeatCount; s++)
                sum += engine.Hands[s].Count;
            return sum;
        }
    }
}
