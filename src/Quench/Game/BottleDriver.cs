using System;
using System.Collections.Generic;
using EFT.CameraControl;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace Quench.Game
{
    /// <summary>Runs every clear bottle, after the frame's animation.</summary>
    public class BottleDriver : MonoBehaviour
    {
        private readonly List<Bottle> _bottles = new List<Bottle>();
        private readonly Looks _looks = new Looks();
        private bool _reported;

        public BottleDriver(IntPtr pointer) : base(pointer)
        {
        }

        [HideFromIl2Cpp]
        internal void Add(Kind kind, GameObject root, Component owner, Item item, Where where)
        {
            MeshRenderer body = Bottle.FindBody(root, kind, where);
            if (body == null)
            {
                return;
            }

            // the same model again, out of the game's pool
            for (int i = _bottles.Count - 1; i >= 0; i--)
            {
                if (_bottles[i].Owns(body))
                {
                    Remove(i);
                }
            }
            _bottles.Add(new Bottle(kind, root, owner, body, item, where));
        }

        /// <summary>The bottle just added for this controller is about to be drunk from.</summary>
        [HideFromIl2Cpp]
        internal void Drink(Component owner, Item item, float amount)
        {
            Bottle bottle = _bottles.Count > 0 ? _bottles[_bottles.Count - 1] : null;
            if (bottle != null && bottle.OwnedBy(owner))
            {
                bottle.Drink(item, amount);
            }
        }

        /// <summary>The bottle this controller has in the hands, or null.</summary>
        [HideFromIl2Cpp]
        internal Bottle InHands(Component owner) => _bottles.Find(b => b.InHands && b.OwnedBy(owner));

        [HideFromIl2Cpp]
        internal Bottle InHands(Item item) => _bottles.Find(b => b.Holds(item));

        public void LateUpdate()
        {
            if (_bottles.Count == 0)
            {
                return;
            }

            // nothing may escape into the game's own code
            try
            {
                Camera camera = CameraManager.Instance?.Camera;
                Vector3 eye = camera != null ? camera.transform.position : default;
                float dt = Time.deltaTime;
                bool on = QuenchPlugin.Enabled.Value, loose = QuenchPlugin.Loose.Value;
                _looks.Refresh();
                for (int i = _bottles.Count - 1; i >= 0; i--)
                {
                    Bottle bottle = _bottles[i];
                    if (bottle.Gone)
                    {
                        Remove(i);
                    }
                    else if (on && bottle.KindOn && (loose || !bottle.IsLoose) && !bottle.Hidden)
                    {
                        bottle.Update(_looks, eye, dt);
                    }
                    else
                    {
                        bottle.Undress();
                    }
                }
            }
            catch (Exception e)
            {
                if (!_reported)
                {
                    _reported = true;
                    QuenchPlugin.Logger.LogError("Quench stopped working properly: " + e);
                }
            }
        }

        [HideFromIl2Cpp]
        private void Remove(int index)
        {
            Bottle bottle = _bottles[index];
            _bottles.RemoveAt(index);
            bottle.Undress();
        }
    }
}
