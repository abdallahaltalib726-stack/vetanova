using System;
using UnityEngine;
using Vetanova.Economy;

namespace Vetanova.Game.World
{
    /// <summary>
    /// A low-poly person. Walks along the sidewalk; customers stop at the counter,
    /// get served, show a mood bubble, then walk on.
    /// </summary>
    public sealed class Walker : MonoBehaviour
    {
        private static readonly Color[] Shirts =
        {
            new Color(0.36f, 0.29f, 1f), new Color(0.95f, 0.38f, 0.31f), new Color(0.07f, 0.64f, 0.42f),
            new Color(1f, 0.78f, 0.24f), new Color(0.36f, 0.75f, 0.92f), new Color(0.97f, 0.71f, 0.78f),
        };
        private static readonly Color[] Skins =
        {
            new Color(0.96f, 0.80f, 0.65f), new Color(0.85f, 0.65f, 0.48f), new Color(0.62f, 0.44f, 0.30f), new Color(0.45f, 0.31f, 0.22f),
        };

        public const float Speed = 2.4f; // units per game-second

        private Vector3 _from, _to, _counter;
        private bool _isCustomer;
        private bool _served;
        private float _waitLeft;
        private Func<float> _deltaTime;
        private Action<Walker> _onReachCounter;
        private Transform _bubble;
        private float _bob;

        public CustomerVisit Visit;

        public static Walker Spawn(Transform parent, System.Random rng, Vector3 from, Vector3 to, Func<float> deltaTime)
        {
            var go = new GameObject("Walker");
            go.transform.SetParent(parent, false);
            var w = go.AddComponent<Walker>();
            w._from = from;
            w._to = to;
            w._deltaTime = deltaTime;
            w.transform.position = from;
            w._bob = (float)rng.NextDouble() * 10f;

            float scale = 0.85f + (float)rng.NextDouble() * 0.3f; // kids and grown-ups
            var shirt = Shirts[rng.Next(Shirts.Length)];
            var skin = Skins[rng.Next(Skins.Length)];
            LowPoly.Part("Legs", go.transform, LowPoly.Cylinder8, Palette.Road, new Vector3(0, 0, 0), new Vector3(0.28f, 0.35f, 0.22f) * scale);
            LowPoly.Part("Body", go.transform, LowPoly.Cylinder8, shirt, new Vector3(0, 0.35f * scale, 0), new Vector3(0.36f, 0.42f, 0.28f) * scale);
            LowPoly.Part("Head", go.transform, LowPoly.Dome, skin, new Vector3(0, 0.78f * scale, 0), new Vector3(0.36f, 0.5f, 0.36f) * scale);
            LowPoly.Part("Chin", go.transform, LowPoly.Dome, skin, new Vector3(0, 0.79f * scale, 0), new Vector3(0.36f, -0.3f, 0.36f) * scale);
            return w;
        }

        /// <summary>Make this walker a customer who stops at <paramref name="counter"/>.</summary>
        public void MakeCustomer(Vector3 counter, CustomerVisit visit, Action<Walker> onReachCounter)
        {
            _isCustomer = true;
            _counter = counter;
            Visit = visit;
            _onReachCounter = onReachCounter;
        }

        /// <summary>Game-seconds this walker needs to reach the counter from where it starts.</summary>
        public static float TravelTime(Vector3 from, Vector3 counter) => Vector3.Distance(from, counter) / Speed;

        /// <summary>Called by the stand after the simulation decided the outcome.</summary>
        public void ShowOutcome(CustomerVisit served)
        {
            Visit = served;
            _served = true;
            _waitLeft = served.Bought ? 0.8f : 0.6f;
            Color c;
            switch (served.Mood)
            {
                case CustomerMood.Happy: c = Palette.Green; break;
                case CustomerMood.Okay: c = Palette.Yellow; break;
                default: c = Palette.Red; break;
            }
            var b = LowPoly.Part("Mood", transform, LowPoly.Dome, c, new Vector3(0, 1.35f, 0), new Vector3(0.38f, 0.38f, 0.38f));
            LowPoly.Part("Mood", b.transform, LowPoly.Dome, c, Vector3.zero, new Vector3(1f, -1f, 1f));
            _bubble = b.transform;
            if (served.Bought)
                LowPoly.Part("Cup", transform, LowPoly.Cylinder8, Palette.Lemon, new Vector3(0.22f, 0.5f, 0), new Vector3(0.12f, 0.2f, 0.12f));
        }

        private void Update()
        {
            float dt = _deltaTime != null ? _deltaTime() : Time.deltaTime;
            if (dt <= 0f) return;

            if (_bubble != null) _bubble.localPosition = new Vector3(0, 1.35f + Mathf.Sin(Time.time * 6f) * 0.05f, 0);

            Vector3 target;
            if (_isCustomer && !_served)
            {
                target = _counter;
                if (MoveTowards(target, dt))
                {
                    if (_onReachCounter != null)
                    {
                        var cb = _onReachCounter;
                        _onReachCounter = null;
                        cb(this);
                    }
                }
                return;
            }

            if (_waitLeft > 0f)
            {
                _waitLeft -= dt;
                return;
            }

            if (MoveTowards(_to, dt)) Destroy(gameObject);
        }

        private bool MoveTowards(Vector3 target, float dt)
        {
            var pos = transform.position;
            var flat = new Vector3(target.x, pos.y, target.z);
            var next = Vector3.MoveTowards(pos, flat, Speed * dt);
            var dir = flat - pos;
            if (dir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            _bob += dt * 12f;
            next.y = Mathf.Abs(Mathf.Sin(_bob)) * 0.06f;
            transform.position = next;
            return (new Vector3(next.x, 0, next.z) - new Vector3(flat.x, 0, flat.z)).sqrMagnitude < 0.0004f;
        }
    }
}
