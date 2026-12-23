using System.Collections.Generic;
using Rein.Core;
using Rein.Player;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Rein.Level
{
    /// <summary>
    /// Petunjuk halus untuk jalan rahasia (<see cref="SecretWall"/> / <see cref="CrackedBlock"/>):
    /// sesekali debu halus berjatuhan dari sisi yang menghadap ruang terbuka, dan (opsional)
    /// dinding berdenyut sedikit lebih terang, lebih jelas saat Rein mendekat.
    /// Cukup terlihat bagi pemain yang jeli, tidak mencolok bagi yang lewat begitu saja.
    /// Berhenti sendiri setelah rahasianya terbuka.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class SecretHint : MonoBehaviour
    {
        [SerializeField] private Tilemap solid;
        [SerializeField] private PlayerController player;

        [Header("Debu")]
        [SerializeField] private Vector2 dustInterval = new Vector2(0.7f, 1.6f);
        [SerializeField] private Color dustColor = new Color(0.8f, 0.79f, 0.9f);

        [Header("Denyut (kosongkan render untuk mematikan)")]
        [SerializeField] private SpriteRenderer render;
        [Tooltip("Seberapa jauh warna bergeser ke putih di puncak denyut.")]
        [SerializeField, Range(0f, 0.3f)] private float pulse = 0.07f;
        [Tooltip("Dalam radius ini (petak) denyut perlahan menguat penuh; di luar radius hanya sepertiganya.")]
        [SerializeField] private float nearRadius = 6f;

        private readonly List<Vector2> seamPos = new();
        private readonly List<float> seamDir = new();
        private BoxCollider2D box;
        private Bounds roomBounds;
        private SecretWall wall;
        private CrackedBlock crack;
        private Color baseColor;
        private float timer;
        private float near;

        /// <summary>Jumlah titik tepi tempat debu bisa muncul.</summary>
        public int SeamCount => seamPos.Count;

        private bool Active =>(wall == null || !wall.Revealed) && (crack == null || !crack.Broken);

        private void Awake()
        {
            box = GetComponent<BoxCollider2D>();
            wall = GetComponent<SecretWall>();
            crack = GetComponent<CrackedBlock>();
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (solid == null)
                foreach (Tilemap tm in FindObjectsByType<Tilemap>())
                    if (tm.name == "Solid") solid = tm;
            if (render != null) baseColor = render.color;
            Room room = GetComponentInParent<Room>();
            if (room != null) roomBounds = room.GetComponent<BoxCollider2D>().bounds;
            timer = Random.Range(0f, dustInterval.y);
            FindSeams();
        }

        /// <summary>Titik-titik di tepi blok yang bersebelahan dengan ruang kosong (tempat debu terlihat).</summary>
        private void FindSeams()
        {
            Bounds b = box.bounds;
            int x0 = Mathf.RoundToInt(b.min.x), x1 = Mathf.RoundToInt(b.max.x);
            int y0 = Mathf.RoundToInt(b.min.y), y1 = Mathf.RoundToInt(b.max.y);
            for (int x = x0; x < x1; x++)
            {
                TryAdd(new Vector3Int(x, y0 - 1, 0), new Vector2(x + 0.5f, y0), -90f);
                TryAdd(new Vector3Int(x, y1, 0), new Vector2(x + 0.5f, y1), 90f);
            }
            for (int y = y0; y < y1; y++)
            {
                TryAdd(new Vector3Int(x0 - 1, y, 0), new Vector2(x0, y + 0.5f), 180f);
                TryAdd(new Vector3Int(x1, y, 0), new Vector2(x1, y + 0.5f), 0f);
            }
        }

        private void TryAdd(Vector3Int neighbour, Vector2 pos, float dir)
        {
            if (solid != null && solid.HasTile(neighbour)) return;
            // Sisi yang menghadap ke luar room (mis. ruang rahasia di atas) tidak terlihat pemain.
            if (roomBounds.size != Vector3.zero && !roomBounds.Contains(new Vector3(neighbour.x + 0.5f, neighbour.y + 0.5f, roomBounds.center.z))) return;
            seamPos.Add(pos);
            seamDir.Add(dir);
        }

        private void Update()
        {
            if (!Active)
            {
                if (render != null && pulse > 0f)
                {
                    Color c = baseColor;
                    c.a = render.color.a;
                    render.color = c;
                }
                enabled = false;
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            timer -= dt;
            if (timer <= 0f && seamPos.Count > 0)
            {
                timer = Random.Range(dustInterval.x, dustInterval.y);
                int i = Random.Range(0, seamPos.Count);
                float dir = seamDir[i];
                Vector2 along = dir is 90f or -90f ? Vector2.right : Vector2.up;
                Vector2 outward = new Vector2(Mathf.Cos(dir * Mathf.Deg2Rad), Mathf.Sin(dir * Mathf.Deg2Rad));
                Vector2 pos = seamPos[i] + along * Random.Range(-0.4f, 0.4f) + outward * 0.08f;
                // Debu jatuh perlahan; dari sisi samping sedikit terdorong keluar dulu.
                GameFx.Burst(pos, dustColor, Random.value < 0.3f ? 2 : 1, 0.5f, 1.4f, 0.16f, 0.6f, dir == 90f ? 90f : dir, 50f);
            }

            if (render != null && pulse > 0f)
            {
                float target = 0f;
                if (player != null)
                {
                    Vector2 closest = box.ClosestPoint(player.BodyCenter);
                    target = Vector2.Distance(closest, player.BodyCenter) < nearRadius ? 1f : 0f;
                }
                near = Mathf.MoveTowards(near, target, dt * 0.8f);
                float wave = Mathf.Sin(Time.time * 1.8f) * 0.5f + 0.5f;
                float amount = pulse * wave * Mathf.Lerp(0.35f, 1f, near);
                Color c = Color.Lerp(baseColor, Color.white, amount);
                c.a = render.color.a;
                render.color = c;
            }
        }
    }
}
