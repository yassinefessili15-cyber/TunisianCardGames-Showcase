using System;
using System.Collections.Generic;

namespace TunisianChkobba.Core
{
    public enum ChkobbaPhase
    {
        Idle = 0,
        OpeningCutChoice = 1,
        Playing = 2,
        RoundOver = 3,
        MatchOver = 4
    }

    public static class ChkobbaMoveError
    {
        public const string None = "";
        public const string WrongPhase = "WRONG_PHASE";
        public const string NotYourTurn = "NOT_YOUR_TURN";
        public const string CardNotInHand = "CARD_NOT_IN_HAND";
        public const string TableCardNotFound = "TABLE_CARD_NOT_FOUND";
        public const string ExactMatchRequired = "EXACT_MATCH_REQUIRED";
        public const string SumMismatch = "SUM_MISMATCH";
        public const string CaptureAvailable = "CAPTURE_AVAILABLE";
        public const string EmptySelection = "EMPTY_SELECTION";
    }

    [Serializable]
    public struct ChkobbaRoundSummary
    {
        public int RoundNumber;
        public int[] CardCounts;     // [2]
        public int[] DinariCounts;   // [2]
        public int[] SevensCounts;   // [2]
        public int[] SixesCounts;    // [2]

        public int[] KartaPts;       // [2] 0 or 1
        public int[] DinariPts;      // [2] 0 or 1
        public int[] El7ayyaPts;     // [2] 0 or 1
        public int[] BermilaPts;     // [2] 0 or 1
        public int[] ChkobbaPts;     // [2] 0+

        public bool KartaBaji;
        public bool DinariBaji;
        public bool BermilaBaji;
        public bool BermilaUsedSixesTiebreaker;

        public int All10DinariTeam;  // -1 none, 0 or 1 instant win team
        public int[] RoundTotals;    // [2]
        public int[] CumulativeTotals; // [2]

        public bool MatchEnded;
        public int WinningTeam;      // -1 none, 0 or 1
        public bool IsTiebreakerNeeded;
    }

    public struct ChkobbaPlayResult
    {
        public bool Success;
        public string ErrorCode;
        public int Seat;
        public int Team;
        public ChkobbaCard PlayedCard;
        public bool WasCapture;
        public List<ChkobbaCard> CapturedCards;
        public bool WasChkobba;
        public bool WasEl7ayyaCaptured;
        public bool DealtNextBatch;
        public bool RoundEnded;
        public ChkobbaRoundSummary RoundSummary;
    }

    /// <summary>
    /// Deterministic, server-authoritative Tunisian Chkobba Rule Engine shared identically
    /// across Offline, LAN, and Online UGS sessions.
    /// Implements:
    /// - 40-card deck (Las=1, 2..7, Mjira=8, Kawwal=9, Rai=10)
    /// - 1v1 (2 seats) and 2v2 (4 seats: Team 0 = Seats 0&2, Team 1 = Seats 1&3)
    /// - Opening Cut & Peek Ritual (القصّة): KEEP vs TABLE
    /// - Opening Table Redeal Guard (3 or 4 cards of same value -> automatic reshuffle & redeal)
    /// - Exact Single-Card Match strict priority over multi-card subset sums
    /// - Mandatory capture guard (cannot throw when legal capture exists)
    /// - Chkobba (+1) table sweep EXCEPT on very last card played in round
    /// - Last capturer receives remaining table cards at round end
    /// - Karta, Dinari, El 7ayya (7♦), Bermila (7s -> 6s tiebreaker), Chkobba, Baji ties,
    ///   All 10 Dinari instant match win, Target 11 or 21 with strict-lead tiebreaker round.
    /// </summary>
    public sealed class ChkobbaMatchEngine
    {
        public ChkobbaRulesConfig Rules { get; private set; }
        public ChkobbaPhase Phase { get; private set; } = ChkobbaPhase.Idle;
        public int SeatCount => Rules.SeatCount;

        public int RoundNumber { get; private set; }
        public int DealerSeat { get; private set; }
        public int CutterSeat { get; private set; }
        public int CurrentTurnSeat { get; private set; }
        public int LastCaptureTeam { get; private set; } = -1;
        public int OpeningRedealCount { get; private set; }

        public bool HasPendingCutCard { get; private set; }
        public ChkobbaCard PendingCutCard { get; private set; }
        public bool LastCutKeptInHand { get; private set; }

        public List<ChkobbaCard> Deck { get; } = new List<ChkobbaCard>(ChkobbaCard.TotalCards);
        public List<ChkobbaCard>[] Hands { get; private set; }
        public List<ChkobbaCard> TableCards { get; } = new List<ChkobbaCard>(16);
        public List<ChkobbaCard>[] CapturedByTeam { get; } = { new List<ChkobbaCard>(40), new List<ChkobbaCard>(40) };
        public List<ChkobbaCard>[] ChkobbaSweepCards { get; } = { new List<ChkobbaCard>(8), new List<ChkobbaCard>(8) };
        public int[] RoundChkobbaCount { get; } = new int[2];
        public int[] MatchScores { get; } = new int[2];
        public List<ChkobbaRoundSummary> RoundHistory { get; } = new List<ChkobbaRoundSummary>();
        public ChkobbaRoundSummary LastRoundSummary { get; private set; }
        public int MatchWinnerTeam { get; private set; } = -1;

        private System.Random _rng;
        private int _seed;

        public ChkobbaMatchEngine(ChkobbaRulesConfig rules, int seed = 0)
        {
            rules.Sanitize();
            Rules = rules;
            _seed = seed != 0 ? seed : Environment.TickCount;
            _rng = new System.Random(_seed);
            Hands = new List<ChkobbaCard>[SeatCount];
            for (int i = 0; i < SeatCount; i++)
                Hands[i] = new List<ChkobbaCard>(3);
        }

        public static int TeamOf(int seat) => seat & 1;

        public void ResetMatch(ChkobbaRulesConfig rules, int seed = 0, int initialDealerSeat = 0)
        {
            rules.Sanitize();
            Rules = rules;
            _seed = seed != 0 ? seed : Environment.TickCount;
            _rng = new System.Random(_seed);

            Hands = new List<ChkobbaCard>[SeatCount];
            for (int i = 0; i < SeatCount; i++)
                Hands[i] = new List<ChkobbaCard>(3);

            RoundNumber = 0;
            DealerSeat = ((initialDealerSeat % SeatCount) + SeatCount) % SeatCount;
            MatchScores[0] = 0;
            MatchScores[1] = 0;
            MatchWinnerTeam = -1;
            RoundHistory.Clear();
            LastRoundSummary = default;
            Phase = ChkobbaPhase.Idle;
        }

        public void StartNewRound()
        {
            if (Phase == ChkobbaPhase.MatchOver)
                return;

            if (RoundNumber > 0)
                DealerSeat = (DealerSeat + 1) % SeatCount;

            RoundNumber++;
            OpeningRedealCount = 0;
            BeginDealInternal(forcedDeckOrder: null);
        }

        /// <summary>
        /// Deterministic test helper to start a round with a caller-supplied deck order (index 0 = top of deck).
        /// </summary>
        public void StartRoundWithDeckForTest(List<ChkobbaCard> topFirstDeck, int dealerSeat = 0)
        {
            if (topFirstDeck == null || topFirstDeck.Count != ChkobbaCard.TotalCards)
                throw new ArgumentException("Deck must contain exactly 40 cards.", nameof(topFirstDeck));

            DealerSeat = ((dealerSeat % SeatCount) + SeatCount) % SeatCount;
            if (RoundNumber == 0) RoundNumber = 1;
            OpeningRedealCount = 0;
            BeginDealInternal(topFirstDeck);
        }

        private void BeginDealInternal(List<ChkobbaCard> forcedDeckOrder)
        {
            ClearRoundCollections();

            if (forcedDeckOrder != null)
            {
                Deck.AddRange(forcedDeckOrder);
            }
            else
            {
                Deck.AddRange(ChkobbaCard.CreateFullDeck());
                Shuffle(Deck);
            }

            CutterSeat = (DealerSeat + 1) % SeatCount;
            CurrentTurnSeat = CutterSeat;

            if (Rules.EnableOpeningCut)
            {
                // Cutter cuts the deck and peeks at the bottom/cut card (take top of cut deck deterministically)
                PendingCutCard = PopDeckTop();
                HasPendingCutCard = true;
                Phase = ChkobbaPhase.OpeningCutChoice;
            }
            else
            {
                HasPendingCutCard = false;
                CompleteOpeningDeal(keepCutCard: false, cutCard: default, hasCutCard: false);
            }
        }

        /// <summary>
        /// Cutter decides KEEP (keep cut card in hand, receive 2 more) or TABLE (place cut card on table as card #1).
        /// </summary>
        public bool SubmitOpeningCutChoice(int seat, bool keepInHand)
        {
            if (Phase != ChkobbaPhase.OpeningCutChoice) return false;
            if (seat != CutterSeat || !HasPendingCutCard) return false;

            ChkobbaCard cutCard = PendingCutCard;
            HasPendingCutCard = false;
            LastCutKeptInHand = keepInHand;

            CompleteOpeningDeal(keepInHand, cutCard, hasCutCard: true);
            return true;
        }

        private void CompleteOpeningDeal(bool keepCutCard, ChkobbaCard cutCard, bool hasCutCard)
        {
            // Place cut card either into cutter's hand or as table card #1
            if (hasCutCard)
            {
                if (keepCutCard)
                    Hands[CutterSeat].Add(cutCard);
                else
                    TableCards.Add(cutCard);
            }

            // Deal initial table cards up to 4
            while (TableCards.Count < 4 && Deck.Count > 0)
                TableCards.Add(PopDeckTop());

            // Opening Table Redeal Guard: if 3 or 4 initial table cards share the same value, reshuffle and redeal!
            int safety = 0;
            while (HasThreeOrFourOfSameValue(TableCards) && safety < 25)
            {
                safety++;
                OpeningRedealCount++;
                ClearRoundCollections();
                Deck.AddRange(ChkobbaCard.CreateFullDeck());
                Shuffle(Deck);

                if (hasCutCard)
                {
                    ChkobbaCard newCut = PopDeckTop();
                    if (keepCutCard)
                        Hands[CutterSeat].Add(newCut);
                    else
                        TableCards.Add(newCut);
                }

                while (TableCards.Count < 4 && Deck.Count > 0)
                    TableCards.Add(PopDeckTop());
            }

            // Deal hands up to 3 cards per seat starting from player to dealer's right
            for (int offset = 0; offset < SeatCount; offset++)
            {
                int seat = (DealerSeat + 1 + offset) % SeatCount;
                while (Hands[seat].Count < 3 && Deck.Count > 0)
                    Hands[seat].Add(PopDeckTop());
            }

            CurrentTurnSeat = (DealerSeat + 1) % SeatCount;
            Phase = ChkobbaPhase.Playing;
        }

        public static bool HasThreeOrFourOfSameValue(IReadOnlyList<ChkobbaCard> cards)
        {
            if (cards == null || cards.Count < 3) return false;
            int[] counts = new int[11];
            for (int i = 0; i < cards.Count; i++)
            {
                int v = cards[i].Value;
                if (v >= 1 && v <= 10)
                {
                    counts[v]++;
                    if (counts[v] >= 3) return true;
                }
            }
            return false;
        }

        public bool HasExactSingleMatch(ChkobbaCard card)
        {
            for (int i = 0; i < TableCards.Count; i++)
                if (TableCards[i].Value == card.Value)
                    return true;
            return false;
        }

        /// <summary>
        /// Returns all legal capture card-ID subsets for playing 'card' against current TableCards.
        /// Strict priority: if one or more single-card exact matches exist, ONLY those 1-card captures are legal.
        /// </summary>
        public List<List<ChkobbaCard>> GetLegalCaptures(ChkobbaCard card)
        {
            var results = new List<List<ChkobbaCard>>();
            if (TableCards.Count == 0) return results;

            // 1. Check strict priority: exact single-card matches
            for (int i = 0; i < TableCards.Count; i++)
            {
                if (TableCards[i].Value == card.Value)
                    results.Add(new List<ChkobbaCard> { TableCards[i] });
            }
            if (results.Count > 0)
                return results;

            // 2. Otherwise, find all subset-sum captures of length >= 2 summing to card.Value
            var current = new List<ChkobbaCard>(6);
            FindSubsetsSummingTo(0, card.Value, current, results);
            return results;
        }

        private void FindSubsetsSummingTo(int startIdx, int remaining, List<ChkobbaCard> current, List<List<ChkobbaCard>> results)
        {
            if (remaining == 0)
            {
                if (current.Count >= 2)
                    results.Add(new List<ChkobbaCard>(current));
                return;
            }
            if (remaining < 0 || startIdx >= TableCards.Count)
                return;

            for (int i = startIdx; i < TableCards.Count; i++)
            {
                ChkobbaCard tc = TableCards[i];
                if (tc.Value <= remaining)
                {
                    current.Add(tc);
                    FindSubsetsSummingTo(i + 1, remaining - tc.Value, current, results);
                    current.RemoveAt(current.Count - 1);
                }
            }
        }

        public bool CanCaptureAnything(ChkobbaCard card)
        {
            return GetLegalCaptures(card).Count > 0;
        }

        public string ValidateCapture(int seat, int handCardId, IReadOnlyList<int> tableCardIds)
        {
            if (Phase != ChkobbaPhase.Playing) return ChkobbaMoveError.WrongPhase;
            if (seat != CurrentTurnSeat) return ChkobbaMoveError.NotYourTurn;
            if (!TryFindInHand(seat, handCardId, out ChkobbaCard handCard)) return ChkobbaMoveError.CardNotInHand;
            if (tableCardIds == null || tableCardIds.Count == 0) return ChkobbaMoveError.EmptySelection;

            // Strict exact-single priority rule
            bool exactExists = HasExactSingleMatch(handCard);
            if (exactExists && tableCardIds.Count > 1)
                return ChkobbaMoveError.ExactMatchRequired;

            var seen = new HashSet<int>();
            int sum = 0;
            for (int i = 0; i < tableCardIds.Count; i++)
            {
                int tid = tableCardIds[i];
                if (!seen.Add(tid)) return ChkobbaMoveError.TableCardNotFound;
                if (!TryFindOnTable(tid, out ChkobbaCard tc)) return ChkobbaMoveError.TableCardNotFound;
                sum += tc.Value;
            }

            if (sum != handCard.Value)
                return ChkobbaMoveError.SumMismatch;

            return ChkobbaMoveError.None;
        }

        public string ValidateThrow(int seat, int handCardId)
        {
            if (Phase != ChkobbaPhase.Playing) return ChkobbaMoveError.WrongPhase;
            if (seat != CurrentTurnSeat) return ChkobbaMoveError.NotYourTurn;
            if (!TryFindInHand(seat, handCardId, out ChkobbaCard handCard)) return ChkobbaMoveError.CardNotInHand;

            // Mandatory capture guard: cannot throw a card that has a legal capture on the table
            if (CanCaptureAnything(handCard))
                return ChkobbaMoveError.CaptureAvailable;

            return ChkobbaMoveError.None;
        }

        public ChkobbaPlayResult PlayCapture(int seat, int handCardId, IReadOnlyList<int> tableCardIds)
        {
            string err = ValidateCapture(seat, handCardId, tableCardIds);
            if (!string.IsNullOrEmpty(err))
                return new ChkobbaPlayResult { Success = false, ErrorCode = err, Seat = seat, Team = TeamOf(seat) };

            ChkobbaCard played = RemoveFromHand(seat, handCardId);
            int team = TeamOf(seat);
            var captured = new List<ChkobbaCard>(tableCardIds.Count);
            bool capturedEl7ayya = played.IsEl7ayya;

            for (int i = 0; i < tableCardIds.Count; i++)
            {
                ChkobbaCard tc = RemoveFromTable(tableCardIds[i]);
                captured.Add(tc);
                if (tc.IsEl7ayya) capturedEl7ayya = true;
            }

            CapturedByTeam[team].Add(played);
            CapturedByTeam[team].AddRange(captured);
            LastCaptureTeam = team;

            bool isLastCardOfRound = Deck.Count == 0 && AreAllHandsEmpty();
            bool wasChkobba = TableCards.Count == 0 && !isLastCardOfRound;
            if (wasChkobba)
            {
                RoundChkobbaCount[team]++;
                ChkobbaSweepCards[team].Add(played);
            }

            return FinishTurnAndMaybeEndRound(seat, team, played, true, captured, wasChkobba, capturedEl7ayya);
        }

        public ChkobbaPlayResult PlayThrow(int seat, int handCardId)
        {
            string err = ValidateThrow(seat, handCardId);
            if (!string.IsNullOrEmpty(err))
                return new ChkobbaPlayResult { Success = false, ErrorCode = err, Seat = seat, Team = TeamOf(seat) };

            ChkobbaCard played = RemoveFromHand(seat, handCardId);
            int team = TeamOf(seat);
            TableCards.Add(played);

            return FinishTurnAndMaybeEndRound(seat, team, played, false, null, false, false);
        }

        private ChkobbaPlayResult FinishTurnAndMaybeEndRound(
            int seat, int team, ChkobbaCard played, bool wasCapture,
            List<ChkobbaCard> captured, bool wasChkobba, bool wasEl7ayya)
        {
            bool dealtBatch = false;
            bool roundEnded = false;
            ChkobbaRoundSummary summary = default;

            if (AreAllHandsEmpty())
            {
                if (Deck.Count > 0)
                {
                    DealNextBatch();
                    dealtBatch = true;
                    CurrentTurnSeat = (seat + 1) % SeatCount;
                }
                else
                {
                    // Round over! Remaining table cards go to the last player/team who made a capture.
                    if (TableCards.Count > 0)
                    {
                        int receiver = LastCaptureTeam >= 0 ? LastCaptureTeam : TeamOf((DealerSeat + 1) % SeatCount);
                        CapturedByTeam[receiver].AddRange(TableCards);
                        TableCards.Clear();
                    }
                    summary = ScoreCurrentRound();
                    LastRoundSummary = summary;
                    RoundHistory.Add(summary);
                    roundEnded = true;
                    Phase = summary.MatchEnded ? ChkobbaPhase.MatchOver : ChkobbaPhase.RoundOver;
                    if (summary.MatchEnded) MatchWinnerTeam = summary.WinningTeam;
                }
            }
            else
            {
                CurrentTurnSeat = (seat + 1) % SeatCount;
            }

            return new ChkobbaPlayResult
            {
                Success = true,
                ErrorCode = ChkobbaMoveError.None,
                Seat = seat,
                Team = team,
                PlayedCard = played,
                WasCapture = wasCapture,
                CapturedCards = captured,
                WasChkobba = wasChkobba,
                WasEl7ayyaCaptured = wasEl7ayya,
                DealtNextBatch = dealtBatch,
                RoundEnded = roundEnded,
                RoundSummary = summary
            };
        }

        private void DealNextBatch()
        {
            for (int offset = 0; offset < SeatCount; offset++)
            {
                int s = (DealerSeat + 1 + offset) % SeatCount;
                for (int c = 0; c < 3 && Deck.Count > 0; c++)
                    Hands[s].Add(PopDeckTop());
            }
        }

        public ChkobbaRoundSummary ScoreCurrentRound()
        {
            int[] cards = { CapturedByTeam[0].Count, CapturedByTeam[1].Count };
            int[] dinari = new int[2];
            int[] sevens = new int[2];
            int[] sixes = new int[2];
            int[] el7ayya = new int[2];

            for (int t = 0; t < 2; t++)
            {
                foreach (ChkobbaCard c in CapturedByTeam[t])
                {
                    if (c.IsDinari) dinari[t]++;
                    if (c.IsSeven) sevens[t]++;
                    if (c.IsSix) sixes[t]++;
                    if (c.IsEl7ayya) el7ayya[t] = 1;
                }
            }

            // 1. Karta (> 20 cards = +1; 20-20 = Baji)
            int[] kartaPts = new int[2];
            bool kartaBaji = cards[0] == cards[1];
            if (!kartaBaji)
                kartaPts[cards[0] > cards[1] ? 0 : 1] = 1;

            // 2. Dinari (> 5 Dinari = +1; 5-5 = Baji)
            int[] dinariPts = new int[2];
            bool dinariBaji = dinari[0] == dinari[1];
            if (!dinariBaji)
                dinariPts[dinari[0] > dinari[1] ? 0 : 1] = 1;

            // 3. El 7ayya (7♦ = +1)
            // el7ayya[0..1] already computed

            // 4. Bermila (most 7s -> if 2-2 tie, most 6s -> if 2-2 tie, Baji)
            int[] bermilaPts = new int[2];
            bool bermilaBaji = false;
            bool usedSixes = false;
            if (sevens[0] > sevens[1])
                bermilaPts[0] = 1;
            else if (sevens[1] > sevens[0])
                bermilaPts[1] = 1;
            else
            {
                usedSixes = true;
                if (sixes[0] > sixes[1])
                    bermilaPts[0] = 1;
                else if (sixes[1] > sixes[0])
                    bermilaPts[1] = 1;
                else
                    bermilaBaji = true;
            }

            // 5. Chkobba sweeps (+1 each)
            int[] chkobbaPts = { RoundChkobbaCount[0], RoundChkobbaCount[1] };

            int[] roundTotals =
            {
                kartaPts[0] + dinariPts[0] + el7ayya[0] + bermilaPts[0] + chkobbaPts[0],
                kartaPts[1] + dinariPts[1] + el7ayya[1] + bermilaPts[1] + chkobbaPts[1]
            };

            MatchScores[0] += roundTotals[0];
            MatchScores[1] += roundTotals[1];

            // All 10 Dinari instant match win check
            int all10Team = -1;
            if (Rules.EnableAll10DinariInstantWin)
            {
                if (dinari[0] == 10) all10Team = 0;
                else if (dinari[1] == 10) all10Team = 1;
            }

            bool matchEnded = false;
            int winningTeam = -1;
            bool tiebreakerNeeded = false;

            if (all10Team >= 0)
            {
                matchEnded = true;
                winningTeam = all10Team;
            }
            else if (MatchScores[0] >= Rules.TargetScore || MatchScores[1] >= Rules.TargetScore)
            {
                if (MatchScores[0] != MatchScores[1])
                {
                    matchEnded = true;
                    winningTeam = MatchScores[0] > MatchScores[1] ? 0 : 1;
                }
                else
                {
                    tiebreakerNeeded = true;
                }
            }

            return new ChkobbaRoundSummary
            {
                RoundNumber = RoundNumber,
                CardCounts = cards,
                DinariCounts = dinari,
                SevensCounts = sevens,
                SixesCounts = sixes,
                KartaPts = kartaPts,
                DinariPts = dinariPts,
                El7ayyaPts = el7ayya,
                BermilaPts = bermilaPts,
                ChkobbaPts = chkobbaPts,
                KartaBaji = kartaBaji,
                DinariBaji = dinariBaji,
                BermilaBaji = bermilaBaji,
                BermilaUsedSixesTiebreaker = usedSixes,
                All10DinariTeam = all10Team,
                RoundTotals = roundTotals,
                CumulativeTotals = new[] { MatchScores[0], MatchScores[1] },
                MatchEnded = matchEnded,
                WinningTeam = winningTeam,
                IsTiebreakerNeeded = tiebreakerNeeded
            };
        }

        /// <summary>
        /// Test helper to inject custom board state directly for deterministic rule unit tests.
        /// </summary>
        public void SetCustomStateForTest(
            List<ChkobbaCard> deck,
            List<ChkobbaCard>[] hands,
            List<ChkobbaCard> table,
            int currentTurnSeat,
            int lastCaptureTeam = -1,
            int[] capturedCountsCheck = null)
        {
            ClearRoundCollections();
            if (deck != null) Deck.AddRange(deck);
            for (int s = 0; s < SeatCount; s++)
            {
                Hands[s].Clear();
                if (hands != null && s < hands.Length && hands[s] != null)
                    Hands[s].AddRange(hands[s]);
            }
            if (table != null) TableCards.AddRange(table);
            CurrentTurnSeat = currentTurnSeat;
            LastCaptureTeam = lastCaptureTeam;
            if (RoundNumber == 0) RoundNumber = 1;
            Phase = ChkobbaPhase.Playing;
        }

        public void SetCustomCapturedForScoringTest(
            List<ChkobbaCard> team0Captured,
            List<ChkobbaCard> team1Captured,
            int team0Chkobba = 0,
            int team1Chkobba = 0,
            int preScore0 = 0,
            int preScore1 = 0)
        {
            CapturedByTeam[0].Clear();
            CapturedByTeam[1].Clear();
            if (team0Captured != null) CapturedByTeam[0].AddRange(team0Captured);
            if (team1Captured != null) CapturedByTeam[1].AddRange(team1Captured);
            RoundChkobbaCount[0] = team0Chkobba;
            RoundChkobbaCount[1] = team1Chkobba;
            MatchScores[0] = preScore0;
            MatchScores[1] = preScore1;
            if (RoundNumber == 0) RoundNumber = 1;
        }

        private void ClearRoundCollections()
        {
            Deck.Clear();
            TableCards.Clear();
            for (int i = 0; i < SeatCount; i++) Hands[i].Clear();
            CapturedByTeam[0].Clear();
            CapturedByTeam[1].Clear();
            ChkobbaSweepCards[0].Clear();
            ChkobbaSweepCards[1].Clear();
            RoundChkobbaCount[0] = 0;
            RoundChkobbaCount[1] = 0;
            LastCaptureTeam = -1;
            HasPendingCutCard = false;
        }

        private ChkobbaCard PopDeckTop()
        {
            ChkobbaCard top = Deck[0];
            Deck.RemoveAt(0);
            return top;
        }

        private bool AreAllHandsEmpty()
        {
            for (int i = 0; i < SeatCount; i++)
                if (Hands[i].Count > 0) return false;
            return true;
        }

        private bool TryFindInHand(int seat, int cardId, out ChkobbaCard card)
        {
            var hand = Hands[seat];
            for (int i = 0; i < hand.Count; i++)
            {
                if (hand[i].Id == cardId)
                {
                    card = hand[i];
                    return true;
                }
            }
            card = default;
            return false;
        }

        private ChkobbaCard RemoveFromHand(int seat, int cardId)
        {
            var hand = Hands[seat];
            for (int i = 0; i < hand.Count; i++)
            {
                if (hand[i].Id == cardId)
                {
                    ChkobbaCard c = hand[i];
                    hand.RemoveAt(i);
                    return c;
                }
            }
            throw new InvalidOperationException($"Card {cardId} not in seat {seat} hand.");
        }

        private bool TryFindOnTable(int cardId, out ChkobbaCard card)
        {
            for (int i = 0; i < TableCards.Count; i++)
            {
                if (TableCards[i].Id == cardId)
                {
                    card = TableCards[i];
                    return true;
                }
            }
            card = default;
            return false;
        }

        private ChkobbaCard RemoveFromTable(int cardId)
        {
            for (int i = 0; i < TableCards.Count; i++)
            {
                if (TableCards[i].Id == cardId)
                {
                    ChkobbaCard c = TableCards[i];
                    TableCards.RemoveAt(i);
                    return c;
                }
            }
            throw new InvalidOperationException($"Card {cardId} not on table.");
        }

        private void Shuffle(List<ChkobbaCard> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                ChkobbaCard tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
