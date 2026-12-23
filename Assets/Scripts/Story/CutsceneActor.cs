using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Rein.Story
{
    /// <summary>
    /// NPC yang bisa digerakkan oleh cutscene (berjalan ke x tertentu, muncul/menghilang).
    /// Sprite menghadap ke arah gerak dan sedikit memantul saat berjalan.
    /// </summary>
    public class CutsceneActor : MonoBehaviour
    {
        [SerializeField] private string actorId = "";
        [SerializeField] private SpriteRenderer[] renderers;
        [SerializeField, Range(0f, 1f)] private float startAlpha = 1f;
        [Tooltip("Opsional: sembunyikan aktor ini bila flag cerita ini sudah ada (mis. setelah adegannya selesai).")]
        [SerializeField] private string hideIfFlag = "";
        [Tooltip("Opsional: tampilkan aktor ini bila flag cerita ini sudah ada (mis. NPC yang sudah menunggu di tempat lain).")]
        [SerializeField] private string showIfFlag = "";

        private static readonly Dictionary<string, CutsceneActor> actors = new();
        private float[] baseAlpha;
        private float alpha;

        public static CutsceneActor Find(string id) => id != null && actors.TryGetValue(id, out CutsceneActor a) ? a : null;

        private void Awake()
        {
            if (renderers == null || renderers.Length == 0) renderers = GetComponentsInChildren<SpriteRenderer>();
            baseAlpha = new float[renderers.Length];
            for (int i = 0; i < renderers.Length; i++) baseAlpha[i] = renderers[i].color.a;
            SetAlpha(startAlpha);
        }

        private void Start()
        {
            if (!string.IsNullOrEmpty(showIfFlag) && StoryManager.HasFlag(showIfFlag)) SetAlpha(1f);
            if (!string.IsNullOrEmpty(hideIfFlag) && StoryManager.HasFlag(hideIfFlag)) SetAlpha(0f);
        }

        private bool IsGema => actorId != null && actorId.StartsWith("gema");

        private void OnEnable()
        {
            if (!string.IsNullOrEmpty(actorId)) actors[actorId] = this;
            if (IsGema && renderers != null) foreach (var r in renderers) if (r != null && !StoryUI.SosokGema.Contains(r)) StoryUI.SosokGema.Add(r);
        }

        private void OnDisable()
        {
            if (Find(actorId) == this) actors.Remove(actorId);
            if (IsGema && renderers != null) foreach (var r in renderers) StoryUI.SosokGema.Remove(r);
        }

        public void SetAlpha(float a)
        {
            alpha = a;
            for (int i = 0; i < renderers.Length; i++)
            {
                Color c = renderers[i].color;
                c.a = baseAlpha[i] * a;
                renderers[i].color = c;
            }
        }

        public IEnumerator FadeTo(float target, float seconds)
        {
            float start = alpha;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                SetAlpha(Mathf.Lerp(start, target, t / seconds));
                yield return null;
            }
            SetAlpha(target);
        }

        public IEnumerator MoveTo(float x, float speed)
        {
            Vector3 p = transform.position;
            if (speed <= 0f)
            {
                transform.position = new Vector3(x, p.y, p.z);
                yield break;
            }
            Face(x < p.x);
            float baseY = p.y;
            float t = 0f;
            while (!Mathf.Approximately(transform.position.x, x))
            {
                t += Time.deltaTime;
                p = transform.position;
                p.x = Mathf.MoveTowards(p.x, x, speed * Time.deltaTime);
                p.y = baseY + Mathf.Abs(Mathf.Sin(t * 14f)) * 0.06f;
                transform.position = p;
                yield return null;
            }
            transform.position = new Vector3(x, baseY, p.z);
        }

        public void Face(bool left)
        {
            foreach (SpriteRenderer r in renderers) r.flipX = left;
        }
    }
}
