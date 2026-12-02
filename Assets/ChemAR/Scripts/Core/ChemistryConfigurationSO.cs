using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChemAR.Core
{
    [CreateAssetMenu(fileName = "ChemAR_Configuration", menuName = "ChemAR/Chemistry Configuration", order = 1)]
    public class ChemistryConfigurationSO : ScriptableObject
    {
        [Header("Parametri Spațiali & Tracking (Spatial Engine)")]
        [Tooltip("Distanța maximă (în metri) pentru declanșarea reacției chimice între două cartonașe.")]
        [Range(0.05f, 0.50f)]
        public float reactionDistanceThreshold = 0.20f; // 20 cm

        [Tooltip("Distanța la care apare linia de atracție și avertizarea de proximitate.")]
        [Range(0.10f, 0.80f)]
        public float proximityNoticeThreshold = 0.40f; // 40 cm

        [Tooltip("Timpul (în secunde) în care ancora unui cartonaș este menținută activă dacă este acoperit de mână.")]
        [Range(0.5f, 5.0f)]
        public float occlusionGracePeriod = 2.0f; // 2 secunde

        [Tooltip("Activare filtru adaptiv trece-jos (EMA) pentru eliminarea tremurului cauzat de reflexii.")]
        public bool enableJitterFilter = true;

        [Tooltip("Timpul cât cartonașele trebuie să stea în pragul de reacție înainte de fuziune.")]
        [Range(0.1f, 2.0f)]
        public float reactionHoldTime = 0.4f;

        [Header("Baza de Date: Elemente Chimice")]
        public List<ElementData> elements = new();

        [Header("Baza de Date: Reacții Chimice & Entalpie")]
        public List<ReactionData> reactions = new();

        public ElementData GetElement(string symbol)
        {
            if (string.IsNullOrEmpty(symbol)) return null;
            string target = symbol.Trim();
            return elements.Find(e => string.Equals(e.symbol, target, StringComparison.OrdinalIgnoreCase));
        }

        public ReactionData FindReaction(List<string> candidateSymbols)
        {
            return FindBestReaction(reactions, candidateSymbols);
        }

        /// <summary>
        /// Finds the highest-priority reaction matching candidateSymbols.
        /// Prefers reactions whose reactant set exactly matches the candidate symbols,
        /// and prioritizes reactions involving more distinct reactants (e.g. 4-card or 3-card over 2-card subsets).
        /// </summary>
        public static ReactionData FindBestReaction(IReadOnlyList<ReactionData> pool, IReadOnlyList<string> candidateSymbols)
        {
            if (pool == null || candidateSymbols == null || candidateSymbols.Count < 2) return null;

            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < candidateSymbols.Count; i++)
            {
                string sym = candidateSymbols[i];
                if (!string.IsNullOrWhiteSpace(sym))
                {
                    string clean = sym.Trim();
                    counts[clean] = counts.GetValueOrDefault(clean, 0) + 1;
                }
            }

            if (counts.Count < 2) return null;

            ReactionData best = null;
            int bestScore = int.MinValue;

            for (int i = 0; i < pool.Count; i++)
            {
                var r = pool[i];
                if (r == null || r.reactants == null || r.reactants.Count < 2) continue;

                bool matches = true;
                for (int j = 0; j < r.reactants.Count; j++)
                {
                    var req = r.reactants[j];
                    if (!counts.TryGetValue(req.elementSymbol, out int have) || have < 1)
                    {
                        matches = false;
                        break;
                    }
                }

                if (!matches) continue;

                // Score: exact distinct-symbol match (+1000) + reactants count * 50 - leftover unmatched symbols * 10
                bool exactClusterMatch = r.reactants.Count == counts.Count;
                int leftover = Mathf.Abs(counts.Count - r.reactants.Count);
                int score = (exactClusterMatch ? 1000 : 0) + r.reactants.Count * 50 - leftover * 10;

                if (score > bestScore)
                {
                    bestScore = score;
                    best = r;
                }
            }

            return best;
        }

        [ContextMenu("Populează cu Valorile Implicite ChemAR")]
        public void PopulateDefaults()
        {
            PopulateDefaultsTo(elements, reactions);
        }

        /// <summary>
        /// Single source of truth for default ChemAR elements and reactions (used by both SO and fallback DB).
        /// </summary>
        public static void PopulateDefaultsTo(List<ElementData> targetElements, List<ReactionData> targetReactions)
        {
            targetElements.Clear();
            targetReactions.Clear();

            // 1. Elemente
            targetElements.Add(new ElementData(
                "H", "Hidrogen", 1, 1.008f, 1, 2.20f,
                new Color(0.95f, 0.95f, 0.98f), 0.038f,
                ElementCategory.Nonmetal,
                "Cel mai ușor element chimic. 1 proton și 1 electron de valență."
            ));

            targetElements.Add(new ElementData(
                "O", "Oxigen", 8, 15.999f, 2, 3.44f,
                new Color(0.90f, 0.22f, 0.21f), 0.052f,
                ElementCategory.Nonmetal,
                "Element electronegativ esențial arderii și respirației. Valența standard: 2."
            ));

            targetElements.Add(new ElementData(
                "Na", "Sodiu", 11, 22.990f, 1, 0.93f,
                new Color(0.58f, 0.20f, 0.75f), 0.070f,
                ElementCategory.AlkaliMetal,
                "Metal alcalin foarte reactiv. Cedează ușor 1 electron (Na+)."
            ));

            targetElements.Add(new ElementData(
                "Cl", "Clor", 17, 35.450f, 1, 3.16f,
                new Color(0.18f, 0.70f, 0.28f), 0.062f,
                ElementCategory.Halogen,
                "Halogen reactiv. Acceptă 1 electron devenind anion clorură (Cl-)."
            ));

            targetElements.Add(new ElementData(
                "C", "Carbon", 6, 12.011f, 4, 2.55f,
                new Color(0.18f, 0.18f, 0.20f), 0.055f,
                ElementCategory.Nonmetal,
                "Baza chimiei organice. Tetravalent (valența 4)."
            ));

            targetElements.Add(new ElementData(
                "N", "Azot", 7, 14.007f, 3, 3.04f,
                new Color(0.12f, 0.45f, 0.90f), 0.048f,
                ElementCategory.Nonmetal,
                "Gaz diatomic, 78% din atmosferă. Trivalent (valența 3)."
            ));

            // 2. Reacții (ordonate și evaluate prin potrivire exactă de cluster)
            targetReactions.Add(new ReactionData(
                "R_H2O", "H2O", "Apă", "Dihidrogen monoxid", "2H₂ + O₂ → 2H₂O",
                new List<ReactionStoichiometry> { new("H", 1), new("O", 1) },
                -285.8f, ReactionType.DirectSynthesis, MolecularGeometry.Bent,
                "Covalent Polar (104.5°)",
                "Reacție puternic exotermică. Se formează legături covalente polare orientate la 104.5° cu eliberare de energie (ΔH = -285.8 kJ/mol).",
                new Color(1.0f, 0.45f, 0.1f)
            ));

            targetReactions.Add(new ReactionData(
                "R_NaCl", "NaCl", "Sare de bucătărie", "Clorură de sodiu", "2Na + Cl₂ → 2NaCl",
                new List<ReactionStoichiometry> { new("Na", 1), new("Cl", 1) },
                -411.1f, ReactionType.DirectSynthesis, MolecularGeometry.IonicLattice,
                "Ionic (transfer Na⁺ + Cl⁻)",
                "Reacție redox viguroasă. Transfer complet de electroni cu formare de rețea cristalină ionică (ΔH = -411.1 kJ/mol).",
                new Color(1.0f, 0.85f, 0.2f)
            ));

            targetReactions.Add(new ReactionData(
                "R_CO2", "CO2", "Dioxid de Carbon", "Dioxid de carbon", "C + O₂ → CO₂",
                new List<ReactionStoichiometry> { new("C", 1), new("O", 1) },
                -393.5f, ReactionType.Combustion, MolecularGeometry.Linear,
                "Covalent Dublu O=C=O (180°)",
                "Oxidare completă a carbonului cu legături duble simetrice liniare (ΔH = -393.5 kJ/mol).",
                new Color(1.0f, 0.25f, 0.1f)
            ));

            targetReactions.Add(new ReactionData(
                "R_NH3", "NH3", "Amoniac", "Trihidrură de azot", "N₂ + 3H₂ → 2NH₃",
                new List<ReactionStoichiometry> { new("N", 1), new("H", 1) },
                -46.1f, ReactionType.DirectSynthesis, MolecularGeometry.TrigonalPyramidal,
                "Covalent Polar Piramidal",
                "Sinteza amoniacului generează o moleculă piramidal-trigonală (ΔH = -46.1 kJ/mol).",
                new Color(0.3f, 0.6f, 1.0f)
            ));

            targetReactions.Add(new ReactionData(
                "R_Endo", "NO2", "Dioxid de Azot (Endo)", "Dioxid de azot", "N₂ + 2O₂ → 2NO₂",
                new List<ReactionStoichiometry> { new("N", 1), new("O", 1) },
                +57.2f, ReactionType.ThermalDissociation, MolecularGeometry.TrigonalPlanar,
                "Covalent de Rezonanță",
                "Reacție endotermică (ΔH = +57.2 kJ/mol). Absoarbe căldură din mediu, răcind zona de contact.",
                new Color(0.1f, 0.8f, 1.0f)
            ));

            targetReactions.Add(new ReactionData(
                "R_CH4", "CH4", "Metan", "Tetrahidrură de carbon", "C + 2H₂ → CH₄",
                new List<ReactionStoichiometry> { new("C", 1), new("H", 1) },
                -74.8f, ReactionType.DirectSynthesis, MolecularGeometry.Tetrahedral,
                "Covalent Tetraedric (109.5°)",
                "Hidrocarbură saturată simplă cu 4 legături C–H dispuse tetraedric (ΔH = -74.8 kJ/mol).",
                new Color(0.35f, 0.85f, 0.55f)
            ));

            targetReactions.Add(new ReactionData(
                "R_HCl", "HCl", "Acid Clorhidric", "Clorură de hidrogen", "H₂ + Cl₂ → 2HCl",
                new List<ReactionStoichiometry> { new("H", 1), new("Cl", 1) },
                -184.6f, ReactionType.DirectSynthesis, MolecularGeometry.DiatomicLinear,
                "Covalent Polar H–Cl",
                "Acid tare format prin punere în comun polară de electroni între H și Cl (ΔH = -184.6 kJ/mol).",
                new Color(0.45f, 0.95f, 0.35f)
            ));

            targetReactions.Add(new ReactionData(
                "R_NaOH", "NaOH", "Hidroxid de Sodiu (Bază)", "Hidroxid de sodiu", "2Na + 2H₂O → 2NaOH + H₂",
                new List<ReactionStoichiometry> { new("Na", 1), new("O", 1), new("H", 1) },
                -184.0f, ReactionType.DirectSynthesis, MolecularGeometry.TrigonalPlanar,
                "Ionic Na⁺ + Covalent OH⁻",
                "Bază alcalină puternică formată din cationul Na⁺ și gruparea hidroxil OH⁻ (ΔH = -184.0 kJ/mol).",
                new Color(0.8f, 0.4f, 1.0f)
            ));

            targetReactions.Add(new ReactionData(
                "R_HNO3", "HNO3", "Acid Azotic", "Acid nitric", "4NO₂ + O₂ + 2H₂O → 4HNO₃",
                new List<ReactionStoichiometry> { new("H", 1), new("N", 1), new("O", 1) },
                -135.0f, ReactionType.DirectSynthesis, MolecularGeometry.TrigonalPlanar,
                "Covalent Polar & Rezonanță",
                "Acid mineral tare cu atom central de azot hibridizat sp² (ΔH = -135.0 kJ/mol).",
                new Color(0.95f, 0.55f, 0.2f)
            ));

            targetReactions.Add(new ReactionData(
                "R_CH4_Combustion", "CO2 + 2H2O", "Ardere Completă a Metanului", "Dioxid de carbon și Apă", "CH₄ + 2O₂ → CO₂ + 2H₂O",
                new List<ReactionStoichiometry> { new("C", 1), new("H", 1), new("O", 1) },
                -890.3f, ReactionType.Combustion, MolecularGeometry.Linear,
                "Oxidare Multi-Moleculă (CO₂ + 2H₂O)",
                "Arderea completă a metanului eliberează energie intensă și produce simultan o moleculă de CO₂ și două molecule de H₂O (ΔH = -890.3 kJ/mol).",
                new Color(1.0f, 0.35f, 0.05f)
            ));

            targetReactions.Add(new ReactionData(
                "R_Neutralization", "NaCl + H2O", "Neutralizare Acido-Bazică", "Clorură de sodiu și Apă", "HCl + NaOH → NaCl + H₂O",
                new List<ReactionStoichiometry> { new("H", 1), new("Cl", 1), new("Na", 1), new("O", 1) },
                -57.3f, ReactionType.AcidBaseNeutralization, MolecularGeometry.IonicLattice,
                "Schimb Ionic + Formare Apă (NaCl + H₂O)",
                "Neutralizarea acidului clorhidric cu hidroxid de sodiu formează sare neutră (NaCl) și apă (H₂O) cu degajare moderată de căldură (ΔH = -57.3 kJ/mol).",
                new Color(0.25f, 0.90f, 0.75f)
            ));
        }
    }
}
