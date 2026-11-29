using TMPro;
using UnityEngine;

namespace GardenWise
{
    // owner 4 - forecast board: today, tomorrow and the next days of the level
    public class WeatherBoard : MonoBehaviour
    {
        [SerializeField] private WeatherSystem weather;
        [SerializeField] private TMP_Text todayText;
        [SerializeField] private TMP_Text forecastText;
        [Tooltip("Days shown on the forecast line, starting with yesterday")]
        [SerializeField] private int forecastDays = 6;

        private void OnEnable()
        {
            GameEvents.DayStarted += HandleDayStarted;
            GameEvents.WeatherChanged += HandleWeatherChanged;
        }

        private void OnDisable()
        {
            GameEvents.DayStarted -= HandleDayStarted;
            GameEvents.WeatherChanged -= HandleWeatherChanged;
        }

        private void HandleDayStarted(int day)
        {
            Refresh(day);
        }

        private void HandleWeatherChanged(WeatherType todayWeather)
        {
            Refresh(CurrentDay());
        }

        private static int CurrentDay()
        {
            return GameManager.Instance != null ? GameManager.Instance.CurrentDay : 1;
        }

        private void Refresh(int currentDay)
        {
            if (weather == null) return;

            if (todayText != null)
            {
                todayText.text = "Today: " + WeatherSystem.GetLabel(weather.Today) +
                                 "\nTomorrow: " + WeatherSystem.GetLabel(weather.Tomorrow);
            }

            if (forecastText != null) forecastText.text = BuildForecast(currentDay);
        }

        // a window around today, so a long level (16 days) still fits on one line
        private string BuildForecast(int currentDay)
        {
            int first = Mathf.Max(1, currentDay - 1);
            int last = Mathf.Min(weather.NumberOfDays, first + forecastDays - 1);
            first = Mathf.Max(1, last - forecastDays + 1);

            string line = "";
            for (int day = first; day <= last; day++)
            {
                string entry = "D" + day + " " + WeatherSystem.GetLabel(weather.GetWeather(day));
                if (day == currentDay) entry = "<b><u>" + entry + "</u></b>";
                else if (day < currentDay) entry = "<alpha=#80>" + entry + "<alpha=#FF>";
                line += entry + "   ";
            }
            return line;
        }
    }
}
