using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

[Category("SpellMine")]
public sealed class SpellMinePlayerTests
{
    private GameObject fixture;
    private PlayerStats stats;

    [SetUp]
    public void SetUp()
    {
        fixture = new GameObject("Player stats fixture") { hideFlags = HideFlags.HideAndDontSave };
        fixture.SetActive(false);
        stats = fixture.AddComponent<PlayerStats>();
    }

    [TearDown]
    public void TearDown() => UnityEngine.Object.DestroyImmediate(fixture);

    [Test]
    public void HealingCapsAtMaxHealthAndNotifiesOnlyOnChange()
    {
        stats.Hp = 60;
        var updates = new List<float>();
        stats.HealthChanged += (value, _) => updates.Add(value);
        stats.Hp += 25;
        stats.Hp += 25;
        stats.Hp += 25;
        Assert.That(stats.Hp, Is.EqualTo(stats.MaxHp));
        CollectionAssert.AreEqual(new[] { 85f, 100f }, updates);
    }

    [Test]
    public void LethalDamageSignalsDeathOnce()
    {
        int deaths = 0;
        stats.Died += () => deaths++;
        stats.Hp -= stats.MaxHp + 1;
        stats.Hp -= 10;
        Assert.That(stats.Hp, Is.Zero);
        Assert.That(deaths, Is.EqualTo(1));
    }

    [Test]
    public void ManaCannotBeOverspentOrOverfilled()
    {
        Assert.That(stats.TrySpendMana(75), Is.True);
        Assert.That(stats.TrySpendMana(26), Is.False);
        Assert.That(stats.TrySpendMana(-1), Is.False);
        stats.RestoreMana(float.NaN);
        Assert.That(stats.Mana, Is.EqualTo(25));
        stats.RestoreMana(5);
        Assert.That(stats.Mana, Is.EqualTo(30));
        stats.RestoreMana(100);
        Assert.That(stats.Mana, Is.EqualTo(stats.MaxMana));
    }

    [Test]
    public void FlightRecoversOnlyElapsedStaminaUpToCapacity()
    {
        Assert.That(stats.MaxFlightStamina, Is.EqualTo(40f));
        Assert.That(stats.FlightSpeed, Is.EqualTo(11f));
        Assert.That(stats.AscentSpeed, Is.EqualTo(5.5f));
        Assert.That(stats.ConsumeFlightStamina(100), Is.EqualTo(1.6f).Within(0.001f));
        Assert.That(stats.FlightStamina, Is.Zero);
        stats.RecoverFlightStamina(.5f);
        Assert.That(stats.FlightStamina, Is.EqualTo(stats.FlightStaminaRegenPerSecond * .5f));
        stats.RecoverFlightStamina(100);
        Assert.That(stats.FlightStamina, Is.EqualTo(stats.MaxFlightStamina));
    }

    [Test]
    public void SettingsRoundTripThroughEditorPlayerPrefs()
    {
        // Snapshot raw values, including the distinction between absent keys and defaults.
        var restore = new List<Action>();
        foreach (string key in new[] { "settings.masterVolume", "settings.musicVolume",
                     "settings.effectsVolume", "settings.mouseSensitivity" })
        {
            float value = PlayerPrefs.GetFloat(key);
            if (PlayerPrefs.HasKey(key)) restore.Add(() => PlayerPrefs.SetFloat(key, value));
            else restore.Add(() => PlayerPrefs.DeleteKey(key));
        }
        foreach (string key in new[] { "settings.invertY", "settings.fieldOfView", "settings.fullscreen",
                     "settings.quality", "settings.resolutionWidth", "settings.resolutionHeight",
                     "settings.animateClouds", "settings.animateMist", "settings.highContrast" })
        {
            int value = PlayerPrefs.GetInt(key);
            if (PlayerPrefs.HasKey(key)) restore.Add(() => PlayerPrefs.SetInt(key, value));
            else restore.Add(() => PlayerPrefs.DeleteKey(key));
        }
        try
        {
            SettingsStorage.StoreAudio(.375f, .5f, .75f);
            SettingsStorage.StoreLook(.25f, true, 85);
            SettingsStorage.StoreDisplay(false, 0, new Vector2Int(1280, 720));
            SettingsStorage.StoreInterface(false, false, true);
            SettingsStorage.Save();
            Assert.That(SettingsStorage.Volume, Is.EqualTo(.375f));
            Assert.That(SettingsStorage.Music, Is.EqualTo(.5f));
            Assert.That(SettingsStorage.Effects, Is.EqualTo(.75f));
            Assert.That(SettingsStorage.MouseSensitivity, Is.EqualTo(.25f));
            Assert.That(SettingsStorage.InvertY, Is.True);
            Assert.That(SettingsStorage.FieldOfView, Is.EqualTo(85));
            Assert.That(SettingsStorage.Fullscreen, Is.False);
            Assert.That(SettingsStorage.QualityLevel, Is.Zero);
            Assert.That(SettingsStorage.ResolutionWidth, Is.EqualTo(1280));
            Assert.That(SettingsStorage.ResolutionHeight, Is.EqualTo(720));
            Assert.That(SettingsStorage.AnimateClouds, Is.False);
            Assert.That(SettingsStorage.AnimateMist, Is.False);
            Assert.That(SettingsStorage.HighContrast, Is.True);
            SettingsStorage.StoreLook(-1f, false, 200);
            Assert.That(SettingsStorage.MouseSensitivity, Is.EqualTo(.05f));
            Assert.That(SettingsStorage.FieldOfView, Is.EqualTo(SettingsStorage.MaxFieldOfView));
        }
        finally
        {
            foreach (var action in restore) action();
            PlayerPrefs.Save();
        }
    }
}
