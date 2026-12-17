using System;
using System.Collections.Generic;
using NewWorld.Data;
using UnityEngine;

namespace NewWorld.Simulation
{
    /// <summary>
    /// Regla declarativa de transición física entre tipos de terreno (ej. erosión futura).
    /// La vegetación y los biomas se gestionan en su propia capa sobre la tierra.
    /// </summary>
    [Serializable]
    public struct TileRule
    {
        public string ruleName;
        public bool enabled;
        public TileType sourceType;
        public TileType targetType;
        [Range(0f, 1f)] public float probability;
        public bool requireNeighbor;
        public TileType requiredNeighborType;
        [Range(1, 8)] public int minNeighbors;
        public bool useEightNeighbors;
    }

    /// <summary>
    /// Conjunto de reglas físicas de terreno configurable desde el Inspector.
    /// </summary>
    [CreateAssetMenu(fileName = "TileRuleSet", menuName = "NewWorld/Tile Rule Set")]
    public class TileRuleSet : ScriptableObject
    {
        [SerializeField] private List<TileRule> rules = new List<TileRule>();

        public IReadOnlyList<TileRule> Rules => rules;

        private void OnEnable()
        {
            RemoveLegacyPreBiomeRules();
        }

        public void EnsureDefaultsIfEmpty()
        {
            if (rules == null)
            {
                rules = new List<TileRule>();
            }
            RemoveLegacyPreBiomeRules();
        }

        public void ResetToDefaults()
        {
            rules = new List<TileRule>();
        }

        private void RemoveLegacyPreBiomeRules()
        {
            if (rules == null)
            {
                return;
            }

            for (int i = rules.Count - 1; i >= 0; i--)
            {
                if (rules[i].ruleName == "Densificación Natural de Bosque")
                {
                    rules.RemoveAt(i);
                }
            }
        }
    }
}
