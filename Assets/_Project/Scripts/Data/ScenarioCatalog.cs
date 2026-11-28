using System;
using UnityEngine;

namespace Descent.Data
{
    /// <summary>Explicit menu ordering. Add scenario assets here without changing simulation code.</summary>
    [CreateAssetMenu(fileName = "ScenarioCatalog", menuName = "Descent/Scenario Catalog")]
    public sealed class ScenarioCatalog : ScriptableObject
    {
        [SerializeField] private ScenarioData[] scenarios = Array.Empty<ScenarioData>();
        public int Count => scenarios.Length;
        public ScenarioData this[int index] => scenarios[index];
    }
}
