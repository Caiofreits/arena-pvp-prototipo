using System.Collections.Generic;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Área de arbusto. Pelo GDD, arbusto só esconde quem tem item de furtividade (ver <see cref="VisionSystem"/>).
    /// </summary>
    public sealed class Bush : MonoBehaviour
    {
        public static readonly List<Bush> All = new List<Bush>();

        public float Radius = 1.5f;

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public bool Contains(Vector3 position)
        {
            // A altura conta: quem está no chão ao lado de um platô não está no arbusto de cima.
            return Mathf.Abs(position.y - transform.position.y) < 0.6f && Combat.FlatDistance(position, transform.position) <= Radius;
        }

        /// <summary>O arbusto onde o ponto está, ou nulo.</summary>
        public static Bush Find(Vector3 position)
        {
            foreach (var b in All)
                if (b.Contains(position)) return b;
            return null;
        }

        public static bool AnyContains(Vector3 position)
        {
            foreach (var b in All)
                if (b.Contains(position)) return true;
            return false;
        }
    }

    /// <summary>Faz um objeto flutuar e girar devagar (cristal e orbe das lojas míticas).</summary>
    public sealed class Floater : MonoBehaviour
    {
        public float SpinSpeed = 40f;
        public float BobHeight = 0.25f;
        public float BobSpeed = 1.6f;

        private Vector3 _base;

        private void Start() => _base = transform.position;

        private void Update()
        {
            transform.position = _base + Vector3.up * (Mathf.Sin(Time.time * BobSpeed) * BobHeight);
            transform.Rotate(0f, SpinSpeed * Time.deltaTime, 0f, Space.World);
        }
    }
}
