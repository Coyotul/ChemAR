using System.Collections.Generic;
using ChemAR.Core;
using UnityEngine;

namespace ChemAR.Chemistry
{
    public class ChemistryDatabase
    {
        private static ChemistryDatabase instance;
        public static ChemistryDatabase Instance => instance ??= new ChemistryDatabase();

        private ChemistryConfigurationSO activeConfig;
        private readonly Dictionary<string, ElementData> elements = new();
        private readonly List<ReactionData> reactions = new();

        public ChemistryConfigurationSO Configuration => activeConfig;
        public IReadOnlyDictionary<string, ElementData> Elements => elements;
        public IReadOnlyList<ReactionData> Reactions => reactions;

        public ChemistryDatabase()
        {
            // Try loading ScriptableObject from Resources
            activeConfig = Resources.Load<ChemistryConfigurationSO>("ChemAR_Configuration");
            if (activeConfig != null && activeConfig.elements.Count > 0)
            {
                LoadFromConfiguration(activeConfig);
            }
            else
            {
                var defaultElements = new List<ElementData>();
                var defaultReactions = new List<ReactionData>();
                ChemistryConfigurationSO.PopulateDefaultsTo(defaultElements, defaultReactions);
                foreach (var el in defaultElements)
                {
                    elements[el.symbol] = el;
                }
                reactions.AddRange(defaultReactions);
            }
        }

        public void SetConfiguration(ChemistryConfigurationSO config)
        {
            if (config == null) return;
            activeConfig = config;
            LoadFromConfiguration(config);
        }

        private void LoadFromConfiguration(ChemistryConfigurationSO config)
        {
            elements.Clear();
            reactions.Clear();

            foreach (var el in config.elements)
            {
                if (el != null && !string.IsNullOrEmpty(el.symbol))
                {
                    elements[el.symbol.Trim()] = el;
                }
            }

            foreach (var r in config.reactions)
            {
                if (r != null)
                {
                    reactions.Add(r);
                }
            }
        }

        public ElementData GetElement(string symbol)
        {
            if (activeConfig != null)
            {
                var el = activeConfig.GetElement(symbol);
                if (el != null) return el;
            }

            if (string.IsNullOrEmpty(symbol)) return null;
            elements.TryGetValue(symbol.Trim(), out var fallbackEl);
            return fallbackEl;
        }

        public ReactionData FindReaction(List<string> candidateSymbols)
        {
            if (activeConfig != null)
            {
                var r = activeConfig.FindReaction(candidateSymbols);
                if (r != null) return r;
            }

            return ChemistryConfigurationSO.FindBestReaction(reactions, candidateSymbols);
        }
    }
}
