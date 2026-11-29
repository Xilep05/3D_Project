using UnityEngine;

namespace GardenWise
{
    // owner 1 - singleton that runs the game loop: Menu -> LevelIntro -> Playing (day after day) -> Results
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Scene references (can stay empty in a test scene)")]
        [SerializeField] private GardenGrid garden;
        [SerializeField] private WeatherSystem weather;
        [SerializeField] private WaterManager water;

        [Header("Test")]
        [SerializeField] private LevelData testLevel;
        [SerializeField] private bool startTestLevelOnPlay = false;

        public GameState State { get; private set; }
        public LevelData CurrentLevel { get; private set; }
        public int CurrentDay { get; private set; }
        public Season CurrentSeason { get; private set; }

        public bool IsPlaying
        {
            get { return State == GameState.Playing; }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (startTestLevelOnPlay && testLevel != null) StartLevel(testLevel);
            else SetState(GameState.Menu);
        }

        public void StartLevel(LevelData level)
        {
            CurrentLevel = level;
            CurrentDay = 1;
            CurrentSeason = level.GetSeason(1);

            if (weather != null) weather.SetupLevel(level);
            if (water != null) water.SetupLevel(level);

            SetState(GameState.LevelIntro);
            GameEvents.RaiseSeasonChanged(CurrentSeason);
        }

        // same level, fresh garden and fresh score
        public void RestartLevel()
        {
            if (CurrentLevel != null) StartLevel(CurrentLevel);
        }

        // called by the "Start" button of the intro panel
        public void BeginFirstDay()
        {
            SetState(GameState.Playing);
            GameEvents.RaiseDayStarted(CurrentDay);
        }

        // called by the bell: the night is always simulated in the same order
        // drying / rain / frost, then the drip lines, then each plant grows (or suffers), then the barrel fills
        public void EndDay()
        {
            if (!IsPlaying) return;

            if (garden != null && weather != null)
            {
                foreach (SoilTile tile in garden.Tiles)
                {
                    weather.ApplyNight(tile);
                    if (water != null) water.ApplyDrip(tile);
                    if (tile.CurrentPlant != null) tile.CurrentPlant.GrowOneDay(tile.Moisture, GetGrowthRate(tile));
                }
            }

            if (water != null && weather != null) water.ApplyRain(weather.Today);

            if (CurrentDay >= CurrentLevel.numberOfDays)
            {
                SetState(GameState.Results);
                return;
            }

            CurrentDay++;
            UpdateSeason();
            if (weather != null) weather.NextDay(CurrentDay);
            GameEvents.RaiseDayStarted(CurrentDay);
        }

        public void BackToMenu()
        {
            SetState(GameState.Menu);
        }

        // season x companion planting x compost
        public float GetGrowthRate(SoilTile tile)
        {
            Plant plant = tile != null ? tile.CurrentPlant : null;
            if (plant == null || plant.Data == null) return 1f;

            float rate = SeasonRules.GrowthRate(plant.Data, CurrentSeason);
            if (garden != null && garden.HasCompanionNear(tile)) rate *= SeasonRules.CompanionBonus;
            if (tile.HasCompost) rate *= SeasonRules.CompostBonus;
            return rate;
        }

        private void UpdateSeason()
        {
            Season season = CurrentLevel.GetSeason(CurrentDay);
            if (season == CurrentSeason) return;

            CurrentSeason = season;
            GameEvents.RaiseSeasonChanged(season);
        }

        private void SetState(GameState newState)
        {
            State = newState;
            Debug.Log("Game state: " + newState);
            GameEvents.RaiseGameStateChanged(newState);
        }
    }
}
