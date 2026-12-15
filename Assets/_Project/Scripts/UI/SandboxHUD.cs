using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Redliner.UI
{
    /// <summary>
    /// Minimal sandbox HUD showing controls, current Capoeira/Spell move,
    /// and allowing physics target blocks to be reset with R.
    /// </summary>
    public class SandboxHUD : MonoBehaviour
    {
        private Player.CapoeiraPlayerController player;
        private readonly List<(Rigidbody rb, Vector3 pos, Quaternion rot)> initialBlocks = new();

        private void Start()
        {
            player = FindFirstObjectByType<Player.CapoeiraPlayerController>();

            GameObject targetsRoot = GameObject.Find("PhysicsTargets");
            if (targetsRoot != null)
            {
                foreach (Rigidbody rb in targetsRoot.GetComponentsInChildren<Rigidbody>())
                {
                    initialBlocks.Add((rb, rb.position, rb.rotation));
                }
            }
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            {
                ResetPhysicsTargets();
            }
        }

        private void ResetPhysicsTargets()
        {
            foreach (var entry in initialBlocks)
            {
                if (entry.rb == null) continue;
                entry.rb.linearVelocity = Vector3.zero;
                entry.rb.angularVelocity = Vector3.zero;
                entry.rb.position = entry.pos;
                entry.rb.rotation = entry.rot;
            }
        }

        private void OnGUI()
        {
            GUIStyle boxStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 14,
                alignment = TextAnchor.UpperLeft,
                padding = new RectOffset(12, 12, 10, 10)
            };

            string actionName = player != null ? player.CurrentActionLabel : "Ready";
            int stanceNum = player != null ? player.CurrentStanceNumber : 1;
            string text =
                $"<b>REDLINER — Capoeira & Magic Sandbox</b>\n" +
                $"Move: <b>{actionName}</b> (Stance {stanceNum}/3)\n\n" +
                $"WASD + Shift : Ginga 8-Way Move / Sprint\n" +
                $"C            : Switch Basic Stance (1-3)\n" +
                $"Space        : Jump\n" +
                $"Left Click   : Capoeira Combo + Kick Wave\n" +
                $"Right Click  : Cast Magic Orb\n" +
                $"Q            : Arcane Nova (AoE)\n" +
                $"E            : Esquiva / Au Dodge\n" +
                $"R            : Reset Physics Blocks\n" +
                $"Tab / Esc    : Toggle Mouse Cursor";

            GUI.Box(new Rect(16, 16, 360, 230), text, boxStyle);
        }
    }
}
