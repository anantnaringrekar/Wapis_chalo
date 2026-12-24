using System;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace WapisChalo.Core
{
    /// <summary>
    /// Coordinates top-level game state, cursor locking, time scale, and active input map.
    /// Safe with Unity Enter Play Mode "Disable Domain Reload".
    /// </summary>
    [NoAutoStaticsCleanup]
    public sealed class GameStateManager : MonoBehaviour
    {
        public static GameStateManager Instance { get; private set; }

        [Header("References")]
        [SerializeField] private InputReader _inputReader;
        [SerializeField] private GameState _initialState = GameState.Playing;

        public GameState CurrentState { get; private set; } = GameState.Boot;

        public event Action<GameState, GameState> OnStateChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnEnable()
        {
            if (_inputReader != null)
            {
                _inputReader.PausePressed += HandlePausePressed;
                _inputReader.CancelPressed += HandleCancelPressed;
            }
        }

        private void Start()
        {
            SetState(_initialState);
        }

        private void OnDisable()
        {
            if (_inputReader != null)
            {
                _inputReader.PausePressed -= HandlePausePressed;
                _inputReader.CancelPressed -= HandleCancelPressed;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void SetState(GameState nextState)
        {
            if (CurrentState == nextState)
            {
                return;
            }

            GameState previous = CurrentState;
            CurrentState = nextState;

            ApplyStateSideEffects(nextState);
            OnStateChanged?.Invoke(previous, nextState);
        }

        public void TogglePause()
        {
            if (CurrentState == GameState.Playing)
            {
                SetState(GameState.Paused);
            }
            else if (CurrentState == GameState.Paused)
            {
                SetState(GameState.Playing);
            }
        }

        private void HandlePausePressed()
        {
            if (CurrentState == GameState.Playing)
            {
                SetState(GameState.Paused);
            }
        }

        private void HandleCancelPressed()
        {
            if (CurrentState == GameState.Paused || CurrentState == GameState.Inspecting)
            {
                SetState(GameState.Playing);
            }
        }

        private void ApplyStateSideEffects(GameState state)
        {
            switch (state)
            {
                case GameState.Playing:
                    Time.timeScale = 1f;
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                    _inputReader?.EnablePlayerInput();
                    break;

                case GameState.Paused:
                    Time.timeScale = 0f;
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    _inputReader?.EnableUIInput();
                    break;

                case GameState.MainMenu:
                case GameState.GameOver:
                    Time.timeScale = 1f;
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    _inputReader?.EnableUIInput();
                    break;

                case GameState.Inspecting:
                    Time.timeScale = 1f;
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    _inputReader?.EnableUIInput();
                    break;

                case GameState.Cutscene:
                case GameState.Boot:
                    Time.timeScale = 1f;
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                    _inputReader?.DisableAllInput();
                    break;
            }
        }
    }
}
