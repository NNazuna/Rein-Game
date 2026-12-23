using System.Linq;
using Rein.CameraSystem;
using Rein.Level;
using UnityEngine;

namespace Rein.Player
{
    /// <summary>
    /// Overlay prototipe: judul + petunjuk room (selalu tampil) dan statistik debug
    /// (state, kecepatan, dash, stamina, anchor). Tekan F1 untuk toggle statistik.
    /// PageUp / PageDown: lompat ke room sebelumnya / berikutnya (untuk menguji mekanik).
    /// </summary>
    public class PlayerDebugOverlay : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private bool visible = false;

        private GUIStyle style;
        private GUIStyle roomStyle;

        private void Update()
        {
            // Alat uji: hanya di editor / development build, supaya pemain tidak bisa melompati cerita.
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.f1Key.wasPressedThisFrame) visible = !visible;
            if (keyboard.pageDownKey.wasPressedThisFrame) JumpRoom(+1);
            if (keyboard.pageUpKey.wasPressedThisFrame) JumpRoom(-1);
        }

        private void JumpRoom(int step)
        {
            if (player == null) return;
            Room[] rooms = FindObjectsByType<Room>().OrderBy(r => r.Bounds.xMin).ToArray();
            if (rooms.Length == 0) return;

            int index = System.Array.IndexOf(rooms, Room.Current);
            index = index < 0 ? 0 : Mathf.Clamp(index + step, 0, rooms.Length - 1);
            Room room = rooms[index];

            player.Teleport(room.SpawnPosition);
            room.Enter(player);
            var cam = FindAnyObjectByType<CameraFollow2D>();
            if (cam != null) cam.Snap();
        }

        private void OnGUI()
        {
            if (player == null || (!Application.isEditor && !Debug.isDebugBuild)) return;
            Rein.Core.ReinFont.Apply();
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 16, normal = { textColor = Color.white } };
            roomStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                alignment = TextAnchor.UpperCenter,
                wordWrap = true,
                normal = { textColor = new Color(0.85f, 0.95f, 0.92f) },
            };

            if (!visible) return;
            DrawRoomPanel();

            string text =
                $"State   : {player.State}{(player.Ducking ? " (duck)" : "")}\n" +
                $"Speed   : {player.Speed.x,6:0} , {player.Speed.y,6:0} px/s\n" +
                $"Dash    : {player.Dashes}/{player.MaxDashes}   Stamina : {player.Stamina:0}/{player.MaxStamina:0}{(player.IsTired ? " TIRED" : "")}\n" +
                $"Anchor  : {(player.HasAnchor ? $"tertanam ({player.AnchorSecondsLeft:0.0}s, tegang {player.AnchorStrain01:P0})" : "-")}  jatah udara {player.AnchorCharges}/{player.MaxAnchors}\n" +
                $"Bintang : {MemoryFragment.SecuredCount}\n\n" +
                "Gerak: Panah | Lompat: C | Dash: X | Pegang: Z | Pasak: V\n" +
                "Anchor: V/E = tanam / tarik kembali  |  Bawah + V di tanah = pindahkan jangkar\n" +
                "PageUp/PageDown: pindah room  |  F1: sembunyikan panel ini";

            GUI.Box(new Rect(10, 10, 640, 200), GUIContent.none);
            GUI.Label(new Rect(20, 15, 620, 195), text, style);
        }

        private void DrawRoomPanel()
        {
            Room room = Room.Current;
            if (room == null) return;

            string text = $"<b>{room.Title}</b>\n{room.Hint}";
            if (!string.IsNullOrEmpty(MemoryFragment.LastMemory) && Time.time - MemoryFragment.LastMemoryTime < 6f)
                text += $"\n\n<i>\"{MemoryFragment.LastMemory}\"</i>";

            float w = Mathf.Min(760f, Screen.width - 40f);
            var rect = new Rect((Screen.width - w) * 0.5f, Screen.height - 150f, w, 145f);
            roomStyle.richText = true;
            GUI.Label(rect, text, roomStyle);
        }
    }
}
