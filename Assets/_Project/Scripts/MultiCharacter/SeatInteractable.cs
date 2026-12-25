using UnityEngine;
using WapisChalo.Interaction;

namespace WapisChalo.MultiCharacter
{
    /// <summary>
    /// Optional trigger-volume seat prompt. Sitting down pauses the story so the player
    /// is never forced out of exploration by a timer. Press H to resume story time.
    /// </summary>
    public sealed class SeatInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private MultiCharacterDirector _director;
        [SerializeField] private CharacterId _seatOwner;
        [SerializeField] private string _prompt = "Sit here";

        public string InteractionPrompt => _prompt;

        private void Awake()
        {
            if (_director == null) _director = FindAnyObjectByType<MultiCharacterDirector>();
        }

        public void Configure(MultiCharacterDirector director, CharacterId seatOwner, string prompt)
        {
            _director = director;
            _seatOwner = seatOwner;
            _prompt = prompt;
        }

        public bool CanInteract(GameObject interactor) => _director != null;

        public void Interact(GameObject interactor)
        {
            if (_director != null) _director.SitInSeat(_seatOwner, false);
        }
    }
}
