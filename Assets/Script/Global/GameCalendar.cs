using System;
using System.Globalization;
using UnityEngine;

public class GameCalendar : MonoBehaviour
{
    private static readonly string[] SeasonNames = { "Spring", "Summer", "Fall", "Winter" };

    private static GameCalendar instance;

    public static GameCalendar Instance
    {
        get { return instance; }
    }

    private CalendarSettings settings;
    private float elapsedSeconds;

    public float ElapsedSeconds
    {
        get { return elapsedSeconds; }
    }

    public float NightOverlayOpacity
    {
        get { return settings.nightOverlayOpacity; }
    }

    public bool IsNight
    {
        get
        {
            float cycleDuration = settings.dayDurationSeconds + settings.nightDurationSeconds;
            return elapsedSeconds % cycleDuration >= settings.dayDurationSeconds;
        }
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Debug.LogError("Only one GameCalendar can be active at a time.", this);
            enabled = false;
            return;
        }

        instance = this;
        settings = GameData.Instance.calendarSettings;
        if (!AreSettingsValid(settings))
        {
            Debug.LogError("GameCalendar requires valid calendar settings from GameData.", this);
            instance = null;
            enabled = false;
            return;
        }
    }

    private void Update()
    {
        elapsedSeconds += Time.deltaTime;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    public bool TryRestoreElapsedSeconds(float savedElapsedSeconds)
    {
        if (float.IsNaN(savedElapsedSeconds)
            || float.IsInfinity(savedElapsedSeconds)
            || savedElapsedSeconds < 0f)
        {
            Debug.LogError("The saved calendar time is invalid.", this);
            return false;
        }

        elapsedSeconds = savedElapsedSeconds;
        return true;
    }

    public string GetDisplayText()
    {
        float cycleDuration = settings.dayDurationSeconds + settings.nightDurationSeconds;
        float seasonDuration = cycleDuration * settings.daysPerSeason;
        float yearDuration = seasonDuration * SeasonNames.Length;
        double totalSeconds = elapsedSeconds;
        double cycleIndex = Math.Floor(totalSeconds / cycleDuration);
        double seasonIndex = Math.Floor(totalSeconds / seasonDuration);
        double year = Math.Floor(totalSeconds / yearDuration) + 1;
        int seasonNameIndex = (int)(seasonIndex % SeasonNames.Length);
        return "Year " + year.ToString("0", CultureInfo.InvariantCulture)
            + " | " + SeasonNames[seasonNameIndex];
    }

    private static bool AreSettingsValid(CalendarSettings calendarSettings)
    {
        if (calendarSettings == null
            || float.IsNaN(calendarSettings.dayDurationSeconds)
            || float.IsInfinity(calendarSettings.dayDurationSeconds)
            || calendarSettings.dayDurationSeconds <= 0f
            || float.IsNaN(calendarSettings.nightDurationSeconds)
            || float.IsInfinity(calendarSettings.nightDurationSeconds)
            || calendarSettings.nightDurationSeconds <= 0f
            || float.IsNaN(calendarSettings.nightOverlayOpacity)
            || float.IsInfinity(calendarSettings.nightOverlayOpacity)
            || calendarSettings.nightOverlayOpacity < 0f
            || calendarSettings.nightOverlayOpacity > 1f
            || calendarSettings.daysPerSeason <= 0)
        {
            return false;
        }

        float cycleDuration =
            calendarSettings.dayDurationSeconds + calendarSettings.nightDurationSeconds;
        float seasonDuration = cycleDuration * calendarSettings.daysPerSeason;
        float yearDuration = seasonDuration * SeasonNames.Length;
        return !float.IsInfinity(cycleDuration)
            && !float.IsInfinity(seasonDuration)
            && !float.IsInfinity(yearDuration);
    }
}
