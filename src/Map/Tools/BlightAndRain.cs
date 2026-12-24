using System.Collections.Generic;
using ATSAccessibility.UI.Controls;
using Eremite;
using Eremite.Buildings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// Blight and rain engines from the map, where a sighted player has the game's highlight
	/// overlays:
	///
	/// - B: the blight cysts of the building under the cursor, or else the nearest building
	///   that has any and the way to it, with the settlement's total and the predicted corruption.
	/// - P: the rain engines of the workshop under the cursor, or else the nearest workshop whose
	///   engines run and the way to it.
	/// - Ctrl+B and Ctrl+P: move the cursor to the nearest such building other than the one under it.
	///   The scanner's Backspace returns.
	/// - Ctrl+Shift+P: stop the engines of the workshop under the cursor. A map shortcut with no panel
	///   open: what the panel's Stop button does (<c>BuildingRainpunkPanel.OnStopClicked</c>).
	/// </summary>
	internal static class BlightAndRain {
		public static void RegisterInput() {
			var keys = SettlementMap.Keys;
			keys.Register("settlement.tools.blight", "maptools.bind.blight", () => Say(Blight)).AddBinding(Key.B);
			keys.Register("settlement.tools.blightJump", "maptools.bind.blightJump", () => Jump(BlightRefusal, NearestBlight)).AddBinding(Key.B, ctrl: true);
			keys.Register("settlement.tools.engines", "maptools.bind.engines", () => Say(Engines)).AddBinding(Key.P);
			keys.Register("settlement.tools.enginesJump", "maptools.bind.enginesJump", () => Jump(EnginesRefusal, NearestRunning)).AddBinding(Key.P, ctrl: true);
			keys.Register("settlement.tools.enginesStop", "maptools.bind.enginesStop", () => Say(Stop)).AddBinding(Key.P, ctrl: true, shift: true);
		}

		private static void Say(System.Func<TileInfo, string> read) {
			var tile = SettlementMap.Cursor.Tile;
			if (tile != null) MapToolsRegistration.Say(read(tile));
		}

		// To the nearest building of a kind, or why there is none. With the only one under the cursor
		// there is nowhere to go: "here".
		private static void Jump(System.Func<string> refusal, System.Func<TileInfo, Building, Building> nearest) {
			var tile = SettlementMap.Cursor.Tile;
			if (tile == null) return;
			string why = refusal();
			var building = why == null ? nearest(tile, BuildingOn(tile)) : null;
			if (building != null) Scanner.Scanners.Settlement.JumpCursor(Scanner.SettlementScan.Pos(Footprint.Landing(building, tile.Position)));
			else MapToolsRegistration.Say(why ?? Loc.T("scanner.here"));
		}

		private static Building BuildingOn(TileInfo tile) => tile.VisibleBuilding;

		// The way to the building, by the same steps the direction is counted in.
		private static int Steps(Vector2Int from, Building building) {
			Vector2Int way = Footprint.Landing(building, from) - from;
			return Mathf.Abs(way.x) + Mathf.Abs(way.y);
		}

		// ---- blight ----

		// Why there is no blight to find, or null when there is some.
		private static string BlightRefusal() => !GameMB.ConditionsService.IsBlightActive() ? Loc.T("maptools.blight.none")
			: GameMB.BlightService.GetGlobalActiveCysts() == 0 ? Loc.T("maptools.blight.no_cysts") : null;

		private static bool Blighted(Building building) => building != null && building.HasBlight() && building.GetBuildingBlight().GetActiveCysts() > 0;

		private static Building NearestBlight(TileInfo tile, Building except) {
			Building nearest = null;
			foreach (BuildingBlight blight in GameMB.BuildingsService.BuildingsBlights) {
				if (blight == null || blight.Owner == null || blight.Owner == except || blight.GetActiveCysts() <= 0) continue;
				if (nearest == null || Steps(tile.Position, blight.Owner) < Steps(tile.Position, nearest)) nearest = blight.Owner;
			}
			return nearest;
		}

		private static string Blight(TileInfo tile) {
			string refusal = BlightRefusal();
			if (refusal != null) return refusal;
			var here = BuildingOn(tile);
			if (Blighted(here)) return Cysts(here);
			var nearest = NearestBlight(tile, null);
			string all = Loc.T("maptools.blight.total", new {
				total = GameMB.BlightService.GetGlobalActiveCysts(), percent = GameMB.BlightService.GetPredictedPercentageCorruption().RoundToPerc() });
			return nearest == null ? all
				: Spoken.Join(nearest.DisplayName, Cysts(nearest), Way.Between(tile.Position, Footprint.Landing(nearest, tile.Position))) + ". " + all;
		}

		private static string Cysts(Building building) {
			int count = building.GetBuildingBlight().GetActiveCysts();
			return Localization.Plurals.Text("map.tile.cysts", count, new { count });
		}

		// ---- rain engines ----

		private static bool Installed(Workshop workshop)
			=> workshop != null && workshop.IsFinished() && workshop.HasRainpunk() && workshop.state.rainpunkUnlocked;

		// Why there is no running engine to find, or null when there is one.
		private static string EnginesRefusal() {
			if (!MB.MetaPerksService.IsRainpunkEnabled()) return Loc.T("maptools.engines.locked");
			foreach (Workshop workshop in GameMB.BuildingsService.Workshops.Values)
				if (Installed(workshop) && Running(workshop)) return null;
			return Loc.T("maptools.engines.none_running");
		}

		private static Building NearestRunning(TileInfo tile, Building except) {
			Workshop nearest = null;
			foreach (Workshop workshop in GameMB.BuildingsService.Workshops.Values) {
				if (workshop == except || !Installed(workshop) || !Running(workshop)) continue;
				if (nearest == null || Steps(tile.Position, workshop) < Steps(tile.Position, nearest)) nearest = workshop;
			}
			return nearest;
		}

		private static string Engines(TileInfo tile) {
			if (!MB.MetaPerksService.IsRainpunkEnabled()) return Loc.T("maptools.engines.locked");
			var here = BuildingOn(tile) as Workshop;
			if (Installed(here)) {
				var parts = new List<string>();
				for (int i = 0; i < here.state.engines.Length; i++)
					parts.Add(Loc.T("maptools.engines.engine", new {
						number = i + 1, level = here.state.engines[i].requestedLevel, max = here.model.rainpunk.engines[i].maxLevel }));
				return string.Join(", ", parts);
			}
			var nearest = NearestRunning(tile, null);
			return nearest == null ? Loc.T("maptools.engines.none_running")
				: Spoken.Join(nearest.DisplayName, Way.Between(tile.Position, Footprint.Landing(nearest, tile.Position)));
		}

		// Asked to run, as the panel's Stop button counts it: an engine waiting for water too.
		private static bool Running(Workshop workshop) {
			foreach (var engine in workshop.state.engines)
				if (engine.requestedLevel > 0) return true;
			return false;
		}

		private static string Stop(TileInfo tile) {
			if (!MB.MetaPerksService.IsRainpunkEnabled()) return Loc.T("maptools.engines.locked");
			var building = BuildingOn(tile);
			if (building == null) return Loc.T("maptools.building.none");
			if (!(building is Workshop workshop) || !workshop.HasRainpunk()) return Loc.T("maptools.engines.no_engines");
			if (!Installed(workshop)) return Loc.T("maptools.engines.not_installed");
			if (!Running(workshop)) {
				MB.SoundsManager.PlayFailedSound();
				return Loc.T("maptools.engines.already_stopped");
			}
			if (MB.InputService.IsLocked()) return Loc.T(MB.TutorialService.IsActive() ? "common.press.tutorial_locked" : "common.press.unavailable");
			foreach (var engine in workshop.state.engines) engine.requestedLevel = 0;
			MB.SoundsManager.PlaySoundEffect(MB.Sounds.RainpunkStopButton);
			return Loc.T("maptools.engines.stopped");
		}
	}
}
