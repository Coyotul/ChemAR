using System.Collections.Generic;
using ChemAR.Chemistry;
using ChemAR.Core;
using ChemAR.Render;
using ChemAR.UI;
using UnityEngine;

namespace ChemAR.VuforiaAdapter
{
    public class ActiveVuforiaReaction
    {
        public ReactionData reaction;
        public List<VuforiaTrackedCard> cards = new();
        public MoleculeVisualizer moleculeVisualizer;
        public float startTimestamp;
        public float lostTimestamp;

        public Vector3 ComputeCentroid()
        {
            if (cards == null || cards.Count == 0) return Vector3.zero;
            Vector3 sum = Vector3.zero;
            int valid = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] != null)
                {
                    sum += cards[i].SmoothedPosition;
                    valid++;
                }
            }
            return valid > 0 ? sum / valid : Vector3.zero;
        }
    }

    public class VuforiaReactionController : MonoBehaviour
    {
        public static VuforiaReactionController Instance { get; private set; }

        [Header("Reaction Distance & Safety Thresholds")]
        [Tooltip("Minimum center-to-center distance (meters) so 12cm cards never trigger while overlapping")]
        [SerializeField] private float minReactionDistance = 0.118f;

        [Tooltip("Maximum distance (meters) between neighboring cards in a reaction cluster")]
        [SerializeField] private float reactionDistance = 0.21f;

        [Tooltip("Distance (meters) beyond which an active reaction dissociates automatically")]
        [SerializeField] private float dissociationDistance = 0.28f;

        [Header("Stationary Hold Timing")]
        [Tooltip("Time in seconds cards must stay close AND stationary before reacting (default 1.0s)")]
        [SerializeField] private float reactionTriggerDelay = 1.0f;

        [Tooltip("Grace period in seconds when a card is briefly lost before dissociating")]
        [SerializeField] private float trackingLostGracePeriod = 1.0f;

        [Header("Dependencies (Auto-located if null)")]
        [SerializeField] private ThermalVFXManager thermalVfx;
        [SerializeField] private ChemARUIManager uiManager;

        private readonly List<VuforiaTrackedCard> trackedCards = new();
        private readonly List<ActiveVuforiaReaction> activeReactions = new();
        private string activeCandidateKey;
        private float candidateHoldTimer;
        private float revertCooldownTimer;

        public IReadOnlyList<ActiveVuforiaReaction> ActiveReactions => activeReactions;

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else
            {
                Destroy(gameObject);
                return;
            }

            ReactionResolver.IsExternalReactionControllerActive = true;

            if (thermalVfx == null) thermalVfx = GetComponent<ThermalVFXManager>() ?? FindFirstObjectByType<ThermalVFXManager>();
            if (uiManager == null) uiManager = GetComponent<ChemARUIManager>() ?? FindFirstObjectByType<ChemARUIManager>();
        }

        private void Start()
        {
            if (thermalVfx == null) thermalVfx = FindFirstObjectByType<ThermalVFXManager>();
            if (uiManager == null) uiManager = FindFirstObjectByType<ChemARUIManager>();

            ChemARUIManager.OnRequestRevertAll += DissociateAllReactions;

            trackedCards.Clear();
            trackedCards.AddRange(FindObjectsByType<VuforiaTrackedCard>(FindObjectsSortMode.None));
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                ReactionResolver.IsExternalReactionControllerActive = false;
                Instance = null;
            }
            ChemARUIManager.OnRequestRevertAll -= DissociateAllReactions;
        }

        public void RegisterCard(VuforiaTrackedCard card)
        {
            if (card != null && !trackedCards.Contains(card)) trackedCards.Add(card);
        }

        /// <summary>
        /// Checks whether two physical cards physically overlap in 3D/planar card space.
        /// Prevents false reactions when cards are stacked or overlapping.
        /// </summary>
        public static bool AreCardsOverlapping(Vector3 posA, Quaternion rotA, float widthA, Vector3 posB, Quaternion rotB, float widthB, float minCenterDistance)
        {
            Vector3 delta = posB - posA;
            float dist = delta.magnitude;
            if (dist < minCenterDistance)
            {
                return true;
            }

            // Planar OBB overlap check in Card A's local frame (and Card B's)
            float avgWidth = (widthA + widthB) * 0.5f;
            float planarMin = avgWidth * 0.90f;

            Vector3 localInA = Quaternion.Inverse(rotA) * delta;
            if (Mathf.Abs(localInA.y) < 0.055f && Mathf.Abs(localInA.x) < planarMin && Mathf.Abs(localInA.z) < planarMin)
            {
                return true;
            }

            Vector3 localInB = Quaternion.Inverse(rotB) * (-delta);
            if (Mathf.Abs(localInB.y) < 0.055f && Mathf.Abs(localInB.x) < planarMin && Mathf.Abs(localInB.z) < planarMin)
            {
                return true;
            }

            return false;
        }

        private bool IsClusterOverlapping(IReadOnlyList<VuforiaTrackedCard> cards)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                for (int j = i + 1; j < cards.Count; j++)
                {
                    if (AreCardsOverlapping(
                        cards[i].SmoothedPosition, cards[i].SmoothedRotation, cards[i].Width,
                        cards[j].SmoothedPosition, cards[j].SmoothedRotation, cards[j].Width,
                        minReactionDistance))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private void Update()
        {
            CheckForNewOrUpgradedReactions();
            UpdateActiveReactions();
        }

        private void CheckForNewOrUpgradedReactions()
        {
            if (revertCooldownTimer > 0f)
            {
                revertCooldownTimer -= Time.deltaTime;
                ResetCandidateProgress();
                return;
            }

            // Gather all stably confirmed cards in camera view
            var candidates = new List<VuforiaTrackedCard>();
            for (int i = 0; i < trackedCards.Count; i++)
            {
                var c = trackedCards[i];
                if (c != null && c.IsTracked && c.IsVisibleInCamera() && c.ConfirmedTrackedDuration >= 0.30f)
                {
                    candidates.Add(c);
                }
            }

            if (candidates.Count < 2)
            {
                ResetCandidateProgress();
                return;
            }

            // Build connected spatial clusters within reactionDistance
            var visited = new bool[candidates.Count];
            var bestCluster = (List<VuforiaTrackedCard>)null;
            ReactionData bestReaction = null;
            bool anyOverlapDetected = false;

            for (int i = 0; i < candidates.Count; i++)
            {
                if (visited[i]) continue;

                var cluster = new List<VuforiaTrackedCard>();
                var queue = new Queue<int>();
                visited[i] = true;
                queue.Enqueue(i);

                while (queue.Count > 0)
                {
                    int cur = queue.Dequeue();
                    cluster.Add(candidates[cur]);

                    for (int j = 0; j < candidates.Count; j++)
                    {
                        if (visited[j]) continue;
                        float d = Vector3.Distance(candidates[cur].SmoothedPosition, candidates[j].SmoothedPosition);
                        if (d <= reactionDistance)
                        {
                            visited[j] = true;
                            queue.Enqueue(j);
                        }
                    }
                }

                if (cluster.Count < 2) continue;

                if (IsClusterOverlapping(cluster))
                {
                    anyOverlapDetected = true;
                    continue;
                }

                var reaction = FindBestReactionForCluster(cluster, out var matchedSubset);
                if (reaction != null && matchedSubset != null)
                {
                    if (bestReaction == null || matchedSubset.Count > bestCluster.Count)
                    {
                        bestReaction = reaction;
                        bestCluster = matchedSubset;
                    }
                }
            }

            if (anyOverlapDetected && bestReaction == null)
            {
                activeCandidateKey = null;
                candidateHoldTimer = 0f;
                if (uiManager != null && activeReactions.Count == 0)
                {
                    uiManager.ShowReactionProgressHint("⚠️ Cartonașele se suprapun! Așază-le alături.", 0f, isWarning: true);
                }
                return;
            }

            if (bestReaction == null || bestCluster == null)
            {
                ResetCandidateProgress();
                return;
            }

            // If an active reaction already matches this exact reaction & cards, keep it running
            if (activeReactions.Count > 0)
            {
                var current = activeReactions[0];
                if (current.reaction.reactionId == bestReaction.reactionId && HaveSameCards(current.cards, bestCluster))
                {
                    ResetCandidateProgress(hideHint: true);
                    return;
                }

                // Allow seamless upgrade only if the new reaction involves MORE reactants than the current one
                if (bestCluster.Count <= current.cards.Count)
                {
                    ResetCandidateProgress(hideHint: true);
                    return;
                }
            }

            string key = BuildClusterKey(bestCluster, bestReaction.reactionId);
            if (activeCandidateKey != key)
            {
                activeCandidateKey = key;
                candidateHoldTimer = 0f;
            }

            // Require all participating cards to be held stationary for reactionTriggerDelay (1.0s)
            bool allStationary = true;
            for (int i = 0; i < bestCluster.Count; i++)
            {
                if (!bestCluster[i].IsStationary)
                {
                    allStationary = false;
                    break;
                }
            }

            if (!allStationary)
            {
                candidateHoldTimer = Mathf.Max(0f, candidateHoldTimer - Time.deltaTime * 2.5f);
                if (uiManager != null)
                {
                    uiManager.ShowReactionProgressHint($"✋ Ține cartonașele nemișcate ({bestReaction.productFormula})", candidateHoldTimer / reactionTriggerDelay, isWarning: false);
                }
                return;
            }

            candidateHoldTimer += Time.deltaTime;
            float progress = Mathf.Clamp01(candidateHoldTimer / Mathf.Max(0.1f, reactionTriggerDelay));

            if (uiManager != null)
            {
                uiManager.ShowReactionProgressHint($"⏳ Sinteză {bestReaction.productFormula}...", progress, isWarning: false);
            }

            if (candidateHoldTimer >= reactionTriggerDelay)
            {
                // If upgrading from a smaller subset reaction, cleanly replace it
                if (activeReactions.Count > 0)
                {
                    DissociateReaction(activeReactions[0]);
                }

                TryTriggerReaction(bestCluster, bestReaction);
                ResetCandidateProgress(hideHint: true);
            }
        }

        private ReactionData FindBestReactionForCluster(List<VuforiaTrackedCard> cluster, out List<VuforiaTrackedCard> matchedCards)
        {
            matchedCards = null;
            var symbols = new List<string>(cluster.Count);
            for (int i = 0; i < cluster.Count; i++)
            {
                if (!symbols.Contains(cluster[i].Symbol))
                {
                    symbols.Add(cluster[i].Symbol);
                }
            }

            if (symbols.Count < 2) return null;

            var reaction = ChemistryDatabase.Instance.FindReaction(symbols);
            if (reaction == null || reaction.reactants == null) return null;

            // Filter cluster down to the cards actually participating in the matched reaction
            matchedCards = new List<VuforiaTrackedCard>();
            var usedSymbols = new HashSet<string>();
            for (int i = 0; i < reaction.reactants.Count; i++)
            {
                string reqSym = reaction.reactants[i].elementSymbol;
                for (int j = 0; j < cluster.Count; j++)
                {
                    if (cluster[j].Symbol == reqSym && usedSymbols.Add(reqSym))
                    {
                        matchedCards.Add(cluster[j]);
                        break;
                    }
                }
            }

            if (matchedCards.Count < reaction.reactants.Count)
            {
                matchedCards = null;
                return null;
            }

            return reaction;
        }

        private void ResetCandidateProgress(bool hideHint = false)
        {
            activeCandidateKey = null;
            candidateHoldTimer = 0f;
            if (uiManager != null && (hideHint || activeReactions.Count == 0))
            {
                uiManager.HideReactionProgressHint();
            }
        }

        private void TryTriggerReaction(List<VuforiaTrackedCard> cards, ReactionData reaction)
        {
            if (reaction == null || cards == null || cards.Count < 2) return;

            var activeReaction = new ActiveVuforiaReaction
            {
                reaction = reaction,
                cards = new List<VuforiaTrackedCard>(cards),
                startTimestamp = Time.time
            };

            for (int i = 0; i < cards.Count; i++)
            {
                cards[i].SetReacting(true);
            }

            Vector3 midpoint = activeReaction.ComputeCentroid();

            var molGo = new GameObject($"Molecule_{reaction.productFormula}");
            var molVis = molGo.AddComponent<MoleculeVisualizer>();
            molVis.Initialize(reaction, midpoint);
            activeReaction.moleculeVisualizer = molVis;

            if (thermalVfx != null)
            {
                thermalVfx.TriggerThermalEffect(reaction, midpoint);
            }

            if (uiManager != null)
            {
                uiManager.HideReactionProgressHint();
                uiManager.ShowReactionInfo(reaction);
            }

            activeReactions.Add(activeReaction);
            Debug.Log($"<color=#00e676>[VuforiaReactionController] REACȚIE SINTETIZATĂ: {reaction.reactionEquation} ({cards.Count} cartonașe)</color>");
        }

        private void UpdateActiveReactions()
        {
            for (int i = activeReactions.Count - 1; i >= 0; i--)
            {
                var act = activeReactions[i];
                int lostCount = 0;

                for (int c = 0; c < act.cards.Count; c++)
                {
                    var card = act.cards[c];
                    if (card == null || !card.IsTracked || !card.IsVisibleInCamera())
                    {
                        lostCount++;
                    }
                }

                if (lostCount > 0)
                {
                    if (act.lostTimestamp <= 0f)
                    {
                        act.lostTimestamp = Time.time;
                    }

                    float grace = (lostCount == act.cards.Count) ? 0.6f : trackingLostGracePeriod;
                    if (Time.time - act.lostTimestamp >= grace)
                    {
                        Debug.Log($"[VuforiaReactionController] Cartonaș pierdut (> {grace:F1}s). Disociere automată pentru {act.reaction.reactionEquation}.");
                        DissociateReaction(act);
                        continue;
                    }
                }
                else
                {
                    act.lostTimestamp = 0f;
                }

                // Check if any card was pulled too far from its nearest neighbor in the reaction
                bool separated = false;
                for (int a = 0; a < act.cards.Count; a++)
                {
                    float nearest = float.MaxValue;
                    for (int b = 0; b < act.cards.Count; b++)
                    {
                        if (a == b) continue;
                        float d = Vector3.Distance(act.cards[a].SmoothedPosition, act.cards[b].SmoothedPosition);
                        if (d < nearest) nearest = d;
                    }
                    if (nearest > dissociationDistance)
                    {
                        separated = true;
                        break;
                    }
                }

                if (separated)
                {
                    Debug.Log($"[VuforiaReactionController] Cartonașe depărtate (> {dissociationDistance:F2}m). Disociere automată pentru {act.reaction.reactionEquation}.");
                    DissociateReaction(act);
                    continue;
                }

                if (act.moleculeVisualizer != null)
                {
                    Vector3 midpoint = act.ComputeCentroid();
                    act.moleculeVisualizer.transform.position = Vector3.Lerp(act.moleculeVisualizer.transform.position, midpoint, Time.deltaTime * 18f);
                }
            }
        }

        public void DissociateReaction(ActiveVuforiaReaction act)
        {
            activeReactions.Remove(act);

            if (act.moleculeVisualizer != null)
            {
                Destroy(act.moleculeVisualizer.gameObject);
            }

            for (int i = 0; i < act.cards.Count; i++)
            {
                if (act.cards[i] != null) act.cards[i].SetReacting(false);
            }

            if (activeReactions.Count == 0 && uiManager != null)
            {
                uiManager.HideReactionInfo();
            }
        }

        public void DissociateAllReactions()
        {
            revertCooldownTimer = 1.5f;
            ResetCandidateProgress(hideHint: true);

            for (int i = activeReactions.Count - 1; i >= 0; i--)
            {
                var act = activeReactions[i];
                if (act.moleculeVisualizer != null)
                {
                    Destroy(act.moleculeVisualizer.gameObject);
                }
                for (int c = 0; c < act.cards.Count; c++)
                {
                    if (act.cards[c] != null) act.cards[c].SetReacting(false);
                }
            }
            activeReactions.Clear();

            var allMols = FindObjectsByType<MoleculeVisualizer>(FindObjectsSortMode.None);
            for (int i = 0; i < allMols.Length; i++)
            {
                if (allMols[i] != null) Destroy(allMols[i].gameObject);
            }

            for (int i = 0; i < trackedCards.Count; i++)
            {
                if (trackedCards[i] != null)
                {
                    trackedCards[i].SetReacting(false);
                    trackedCards[i].ForceReset();
                }
            }

            if (uiManager != null)
            {
                uiManager.HideReactionInfo();
            }
        }

        public void ClearAllMemory()
        {
            DissociateAllReactions();
        }

        private static bool HaveSameCards(List<VuforiaTrackedCard> a, List<VuforiaTrackedCard> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (!b.Contains(a[i])) return false;
            }
            return true;
        }

        private static string BuildClusterKey(List<VuforiaTrackedCard> cards, string reactionId)
        {
            var names = new List<string>(cards.Count);
            for (int i = 0; i < cards.Count; i++) names.Add(cards[i].name);
            names.Sort(System.StringComparer.Ordinal);
            return reactionId + ":" + string.Join("|", names);
        }
    }
}
