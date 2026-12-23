using System.Collections.Generic;
using Rein.Core;
using Rein.Player;
using Rein.Story;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Rein.Level
{
    /// <summary>
    /// Jembatan tua yang rapuh (Bab 3). Setelah adegan panik selesai, papan di bawah Rein retak lalu jatuh bila Rein
    /// berdiri diam terlalu lama di tengah jembatan. Ini membayar nasihat Mbah Sum di prolog: "Orang yang jatuh itu
    /// justru yang berhenti di tengah." Papan yang jatuh kembali utuh saat Rein muncul lagi.
    /// </summary>
    public class JembatanRapuh : MonoBehaviour
    {
        [SerializeField] private Tilemap planks;
        [Tooltip("Kolom petak papan pertama dan terakhir yang boleh runtuh (ujung yang menempel tebing tidak ikut).")]
        [SerializeField] private int xMin = 571;
        [SerializeField] private int xMax = 628;
        [Tooltip("Baris petak papan jembatan.")]
        [SerializeField] private int row = 14;
        [Tooltip("Aktif setelah flag ini ada (adegan panik di jembatan selesai).")]
        [SerializeField] private string activeFlag = "done:b3_panik";
        [Tooltip("Lama Rein boleh berdiri diam sebelum papan mulai retak (detik).")]
        [SerializeField] private float standLimit = 1.0f;
        [Tooltip("Lama papan bergetar sebelum jatuh (detik).")]
        [SerializeField] private float crackTime = 0.5f;

        private PlayerController player;
        private readonly Dictionary<Vector3Int, TileBase> fallen = new();
        private float standTimer, crackTimer = -1f;
        private int crackCell;

        public int FallenCount => fallen.Count;

        private void Awake()
        {
            player = FindAnyObjectByType<PlayerController>();
        }

        private void OnEnable()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (player != null) player.Respawned += Restore;
        }

        private void OnDisable()
        {
            if (player != null) player.Respawned -= Restore;
        }

        private bool Active =>
            planks != null && player != null && !player.IsDead &&
            (string.IsNullOrEmpty(activeFlag) || StoryManager.HasFlag(activeFlag)) &&
            !CutscenePlayer.Playing && !StoryUI.IsOpen && !GameFlow.MenuOpen;

        private void FixedUpdate()
        {
            if (!Active) { standTimer = 0f; crackTimer = -1f; return; }

            Vector2 feet = player.transform.position;
            int cell = Mathf.FloorToInt(feet.x);
            bool onBridge = player.OnGround && cell >= xMin && cell <= xMax && Mathf.Abs(feet.y - (row + 1)) < 0.3f;

            if (crackTimer >= 0f)
            {
                crackTimer -= Time.fixedDeltaTime;
                if (crackTimer <= 0f) { Drop(crackCell); crackTimer = -1f; standTimer = 0f; }
                return;
            }

            if (onBridge && Mathf.Abs(player.Speed.x) < 0.5f) standTimer += Time.fixedDeltaTime;
            else standTimer = 0f;

            if (standTimer >= standLimit)
            {
                crackCell = cell;
                crackTimer = crackTime;
                GameAudio.Play("crack", 0.7f);
                GameFx.CameraShake(crackTime, 0.08f, Vector2.zero);
                GameFx.Burst(new Vector2(cell + 0.5f, row + 0.5f), new Color(0.55f, 0.42f, 0.3f), 6, 2f, 0.4f, 0.15f, 10f);
            }
        }

        private void Drop(int cell)
        {
            for (int x = cell - 1; x <= cell + 1; x++)
            {
                if (x < xMin || x > xMax) continue;
                var pos = new Vector3Int(x, row, 0);
                TileBase t = planks.GetTile(pos);
                if (t == null) continue;
                fallen[pos] = t;
                planks.SetTile(pos, null);
            }
            Refresh();
            GameAudio.Play("crumble", 0.8f);
            GameFx.Burst(new Vector2(cell + 0.5f, row), new Color(0.55f, 0.42f, 0.3f), 14, 4f, 0.7f, 0.2f, 14f);
        }

        private void Restore()
        {
            if (fallen.Count == 0) return;
            foreach (var kv in fallen) planks.SetTile(kv.Key, kv.Value);
            fallen.Clear();
            standTimer = 0f; crackTimer = -1f;
            Refresh();
        }

        private void Refresh()
        {
            if (planks.TryGetComponent(out TilemapCollider2D tc)) tc.ProcessTilemapChanges();
            if (planks.TryGetComponent(out CompositeCollider2D composite)) composite.GenerateGeometry();
        }
    }
}
