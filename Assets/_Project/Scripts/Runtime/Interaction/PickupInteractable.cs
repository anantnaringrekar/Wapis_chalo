using UnityEngine;
using UnityEngine.Events;
using WapisChalo.Player;

namespace WapisChalo.Interaction
{
    public enum PickupType
    {
        Generic,
        FlashlightBattery,
        Key,
        Note
    }

    /// <summary>
    /// Reusable world pickup supporting flashlight batteries, keys, notes, and custom UnityEvent hooks.
    /// </summary>
    public sealed class PickupInteractable : MonoBehaviour, IInteractable
    {
        [Header("Pickup")]
        [SerializeField] private PickupType _type = PickupType.Generic;
        [SerializeField] private string _prompt = "Pick Up";
        [SerializeField] private string _itemId = string.Empty;
        [Min(1)] [SerializeField] private int _amount = 1;
        [SerializeField] private bool _destroyOnPickup = true;

        [Header("Feedback")]
        [SerializeField] private AudioClip _pickupClip;
        [SerializeField] private UnityEvent<GameObject> _onPickedUp;

        private bool _consumed;

        public PickupType Type => _type;
        public string ItemId => _itemId;
        public string InteractionPrompt => _prompt;

        public bool CanInteract(GameObject interactor) => !_consumed;

        public void Interact(GameObject interactor)
        {
            if (_consumed)
            {
                return;
            }

            _consumed = true;

            if (_type == PickupType.FlashlightBattery && interactor != null)
            {
                FlashlightController flashlight = interactor.GetComponentInChildren<FlashlightController>();
                if (flashlight != null)
                {
                    flashlight.AddBatteries(_amount);
                }
            }

            if (_pickupClip != null)
            {
                AudioSource.PlayClipAtPoint(_pickupClip, transform.position);
            }

            _onPickedUp?.Invoke(interactor);

            if (_destroyOnPickup)
            {
                gameObject.SetActive(false);
            }
        }
    }
}
