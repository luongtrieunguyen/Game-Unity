using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeonSurvivor
{
    public enum RunState
    {
        Running,
        LevelUp,
        Won,
        Lost
    }

    /// <summary>
    /// Single owner of the run state, timer, XP/level progression, and restart flow.
    /// </summary>
    public class GameLoop : MonoBehaviour
    {
        public static GameLoop Instance { get; private set; }

        [Header("Run Rules")]
        [SerializeField] private float surviveTargetSeconds = 60f;
        [SerializeField] private Vector2 arenaHalfSize = new Vector2(20f, 13f);

        public RunState State { get; private set; } = RunState.Running;
        public float ElapsedSeconds { get; private set; }
        public float RemainingSeconds => Mathf.Max(0f, surviveTargetSeconds - ElapsedSeconds);
        public float SurviveTargetSeconds => surviveTargetSeconds;
        public Vector2 ArenaHalfSize => arenaHalfSize;

        public int Level { get; private set; } = 1;
        public int CurrentXp { get; private set; }
        public int XpToNextLevel { get; private set; } = 5;
        public int Kills { get; private set; }

        public event Action<RunState> StateChanged;
        public event Action StatsChanged;
        public event Action<int> LevelReached;
        public event Action<List<UpgradeOption>> UpgradeChoiceOpened;

        private PlayerController _player;

        private void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            Time.timeScale = 1f;
        }

        public void BindPlayer(PlayerController player)
        {
            _player = player;
        }

        private void Update()
        {
            if (State != RunState.Running)
                return;

            ElapsedSeconds += Time.deltaTime;
            if (ElapsedSeconds >= surviveTargetSeconds)
            {
                ElapsedSeconds = surviveTargetSeconds;
                Win();
                return;
            }

            StatsChanged?.Invoke();
        }

        public void AddXp(int amount)
        {
            if (State != RunState.Running || amount <= 0)
                return;

            CurrentXp += amount;
            if (CurrentXp >= XpToNextLevel)
            {
                CurrentXp -= XpToNextLevel;
                Level++;
                XpToNextLevel = Mathf.RoundToInt(XpToNextLevel * 1.45f + 3);
                LevelReached?.Invoke(Level);
                OpenUpgradeDraft();
            }

            StatsChanged?.Invoke();
        }

        public void RegisterKill()
        {
            if (State != RunState.Running)
                return;

            Kills++;
            StatsChanged?.Invoke();
        }

        public void SelectUpgrade(UpgradeOption option)
        {
            if (State != RunState.LevelUp || option == null)
                return;

            if (_player != null)
                option.Apply(_player);

            Time.timeScale = 1f;
            SetState(RunState.Running);
            StatsChanged?.Invoke();
        }

        public void Win()
        {
            if (State == RunState.Won || State == RunState.Lost)
                return;

            Time.timeScale = 1f;
            SetState(RunState.Won);
            SynthAudio.Instance?.PlayVictory();
            FeedbackManager.Instance?.PlayMilestoneMoment(Color.Lerp(Palette.AccentGold, Palette.PlayerPrimary, 0.25f));
        }

        public void Lose()
        {
            if (State == RunState.Won || State == RunState.Lost)
                return;

            Time.timeScale = 1f;
            SetState(RunState.Lost);
            SynthAudio.Instance?.PlayDefeat();
        }

        public void Restart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void OpenUpgradeDraft()
        {
            List<UpgradeOption> choices = UpgradeCatalog.PickChoices(3);
            Time.timeScale = 0f;
            SetState(RunState.LevelUp);
            UpgradeChoiceOpened?.Invoke(choices);
        }

        private void SetState(RunState next)
        {
            State = next;
            StateChanged?.Invoke(next);
            StatsChanged?.Invoke();
        }
    }
}
