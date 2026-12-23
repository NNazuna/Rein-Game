using UnityEngine;

namespace Rein.Player
{
    /// <summary>
    /// Visual Jangkar: penanda jangkar yang berdenyut dan "tali" ke player.
    /// Warna bergeser dari tenang (teal) ke tegang (merah) saat tali hampir
    /// mencapai batas jarak atau jangkar hampir pudar.
    /// </summary>
    public class AnchorVisuals : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private SpriteRenderer marker;
        [SerializeField] private LineRenderer tether;

        [Header("Warna")]
        [SerializeField] private Color calmColor = new Color32(0x7F, 0xE0, 0xD0, 0xFF);
        [SerializeField] private Color strainedColor = new Color32(0xE8, 0x4A, 0x5F, 0xFF);
        [SerializeField, Range(0f, 1f)] private float tetherAlpha = 0.55f;

        [Header("Animasi")]
        [SerializeField] private float pulseSpeed = 4f;
        [SerializeField] private float pulseAmount = 0.12f;
        [Tooltip("Sisa waktu (detik) saat penanda mulai berkedip.")]
        [SerializeField] private float blinkWhenSecondsLeft = 1f;
        [SerializeField] private float burstDuration = 0.25f;

        private float burstTimer;
        private Color burstColor;
        private Vector2 burstPos;

        private void Reset()
        {
            player = FindAnyObjectByType<PlayerController>();
            marker = GetComponentInChildren<SpriteRenderer>();
            tether = GetComponentInChildren<LineRenderer>();
        }

        private void OnEnable()
        {
            player.AnchorBroken += OnBroken;
            player.AnchorArrived += OnArrived;
        }

        private void OnDisable()
        {
            player.AnchorBroken -= OnBroken;
            player.AnchorArrived -= OnArrived;
        }

        private void OnBroken() => StartBurst(strainedColor);

        private void OnArrived() => StartBurst(calmColor);

        private void StartBurst(Color color)
        {
            burstTimer = burstDuration;
            burstColor = color;
            burstPos = player.AnchorCenter;
        }

        private void LateUpdate()
        {
            bool recalling = player.State == PlayerController.PlayerState.Recall;
            bool visible = player.HasAnchor || recalling;
            Vector2 anchor = player.AnchorCenter;

            if (visible)
            {
                float tension = recalling ? 0f : Mathf.Max(player.AnchorStrain01, 1f - player.AnchorTimeLeft01);
                Color color = Color.Lerp(calmColor, strainedColor, tension * tension);

                bool blinkOff = !recalling && player.AnchorSecondsLeft < blinkWhenSecondsLeft &&
                                Mathf.Repeat(Time.time, 0.16f) < 0.08f;

                marker.enabled = !blinkOff;
                marker.transform.position = anchor;
                float pulse = 1f + Mathf.Sin(Time.time * pulseSpeed * Mathf.PI) * pulseAmount;
                marker.transform.localScale = Vector3.one * pulse;
                marker.color = color;

                tether.enabled = true;
                tether.SetPosition(0, player.BodyCenter);
                tether.SetPosition(1, anchor);
                Color lineColor = color;
                lineColor.a = recalling ? 1f : tetherAlpha;
                tether.startColor = tether.endColor = lineColor;
                return;
            }

            tether.enabled = false;

            if (burstTimer > 0f)
            {
                burstTimer -= Time.deltaTime;
                float t = 1f - Mathf.Clamp01(burstTimer / burstDuration);
                marker.enabled = true;
                marker.transform.position = burstPos;
                marker.transform.localScale = Vector3.one * (1f + t * 1.5f);
                Color c = burstColor;
                c.a = 1f - t;
                marker.color = c;
            }
            else
            {
                marker.enabled = false;
            }
        }
    }
}
