using System;
using UnityEngine;

namespace PerformanceIncrease
{
	internal static class Log
	{
		private const string Tag = "[PerformanceIncrease] ";

		public static void Warn(string message)
		{
			Debug.LogWarning(Tag + message);
		}

		public static void Error(string message, Exception e = null)
		{
			Debug.LogError(Tag + message + (e == null ? "" : "\n" + e));
		}
	}
}
