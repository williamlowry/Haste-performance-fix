using Landfall.Haste;
using UnityEngine.Localization;
using Zorro.Settings;

namespace PerformanceIncrease
{
	/// <summary>Current values, written by the setting classes below.</summary>
	internal static class Settings
	{
		public const string Category = "Performance Increase";

		public static bool Fixes = true;
		public static bool Sleep = false;
	}

	[HasteSetting]
	public class PerformanceIncreaseFixesSetting : BoolSetting, IExposedSetting
	{
		private const string Key = "PerformanceIncrease.Fixes";

		protected override bool GetDefaultValue() => true;

		public override void ApplyValue()
		{
			Settings.Fixes = Value;
		}

		public override void Load(ISettingsSaveLoad loader)
		{
			Value = !loader.TryLoadBool(Key, out bool v) || v;
			ApplyValue();
		}

		public override void Save(ISettingsSaveLoad saver) => saver.SaveBool(Key, Value);

		public override LocalizedString OffString => new UnlocalizedString("Off");

		public override LocalizedString OnString => new UnlocalizedString("On");

		public LocalizedString GetDisplayName() => new UnlocalizedString("Performance fixes (from the next level on)");

		public string GetCategory() => Settings.Category;
	}

	[HasteSetting]
	public class PerformanceIncreaseSleepSetting : BoolSetting, IExposedSetting
	{
		private const string Key = "PerformanceIncrease.Sleep";

		protected override bool GetDefaultValue() => false;

		public override void ApplyValue()
		{
			Settings.Sleep = Value;
		}

		public override void Load(ISettingsSaveLoad loader)
		{
			Value = loader.TryLoadBool(Key, out bool v) && v;
			ApplyValue();
		}

		public override void Save(ISettingsSaveLoad saver) => saver.SaveBool(Key, Value);

		public override LocalizedString OffString => new UnlocalizedString("Always running (as in the game)");

		public override LocalizedString OnString => new UnlocalizedString("Asleep until you are within 1500 m");

		public LocalizedString GetDisplayName() => new UnlocalizedString("Obstacles far away (singleplayer)");

		public string GetCategory() => Settings.Category;
	}
}
