using System.Linq;
using ATSAccessibility.Input;
using ATSAccessibility.Map;
using ATSAccessibility.Map.Tools;
using ATSAccessibility.UI.Tooltips;
using Eremite.Model;
using Eremite.Model.Configs;
using Eremite.Model.DynamicTexts;
using Eremite.Services.Monitors;

namespace ATSAccessibility.Screens.Guidance {
	/// <summary>
	/// The mod's own texts in place of those of the game's that explain the mouse or a key the mod
	/// replaces ("Select the axe icon ... and drag the pointer over the trees"). Each keeps what the
	/// game's text teaches and gives the mod's way only, with the keys as the player has them set.
	/// The tutorial bubble's are in <see cref="TutorialGuide"/>.
	/// </summary>
	internal static class OperatingTexts {
		/// <summary>An alert's description. Known by the monitor that raised it, the object its click
		/// handler belongs to.</summary>
		public static string Alert(MonitorAlert alert) {
			switch (alert.clickCallback?.Target) {
				case NoTreesMarkedMonitor _: return Loc.T("guidance.alert.no_trees_marked", new { mark = InputManager.KeyOf(TreeMarking.ToggleKey) });
				case TooManyTreesMarkedMonitor _: return Loc.T("guidance.alert.too_many_trees_marked", new { mark = InputManager.KeyOf(TreeMarking.ToggleKey) });
				case NewOrdersMonitor _: return Loc.T("guidance.alert.new_orders", new { open = InputManager.KeyOf("settlement.go.orders") });
				case NoBuildersMonitor _: return Loc.T("guidance.alert.no_builders", new { remove = InputManager.KeyOf("ui.secondary") });
				case ReputationRewardsMonitor _: return Loc.T("guidance.alert.blueprint", new { next = Next, press = Press, stop = Waiting });
				case SeasonRewardsMonitor _: return Loc.T("guidance.alert.cornerstone", new { next = Next, press = Press, stop = Waiting });
				case DeadlyHostilityMonitor _:
					return Loc.T("guidance.alert.hostility", new { go = InputManager.KeyOf("settlement.go.status"), details = InputManager.KeyOf("ui.details") });
				default: return alert.description;
			}
		}

		/// <summary>A good's description. One explains the mouse: the Scrolls of the first tutorial,
		/// which the player is to change for another good in a glade event.</summary>
		public static string Good(GoodModel good)
			=> good.description != null && good.description.key == "Good_ScrollsTutorial_Desc"
				? Loc.T("guidance.good.scrolls", new { press = Press }) : good.Description;

		/// <summary>Whether an encyclopedia topic is the game's list of its own keys.</summary>
		public static bool IsShortcuts(WikiTopic topic) => topic.hasDynamicText && topic.dynamicText is KeybindsWikiTopicText;

		/// <summary>That topic: the game's own list line by line, with the mod's keys in it. A line whose
		/// key has no counterpart here is left out (the resource and recipe overlays, continuous
		/// construction). A key that does something else here than the game's has the mod's name for it
		/// (the other overlays, destroying, the camera). After the game's lines on holding a key come
		/// the mod's other held keys.</summary>
		public static void Shortcuts(DetailsDoc doc, WikiTopic topic) {
			var texts = (KeybindsWikiTopicText)topic.dynamicText;
			doc.Line(Loc.T("guidance.shortcuts.intro"));
			string press = InputManager.KeyOf(SettlementMap.Actions.Activate);
			Section(doc, texts.generalText, Loc.T("guidance.shortcuts.tree", new { press }), Loc.T("guidance.shortcuts.marked_tree", new { press }));
			Pressed(doc, TreeMarking.ToggleKey, "guidance.shortcuts.single_tree");
			Pressed(doc, ModeKeys.FinishNoEdge);
			// In place of the game's "Reset camera": H moves the cursor, and the camera with it.
			Pressed(doc, SettlementMap.Actions.Home);
			Pressed(doc, "settlement.events.jump");
			Pressed(doc, "settlement.go.woodcutters");
			Pressed(doc, BuildTools.Destroy);
			var unasked = InputManager.Find(BuildTools.Destroy)?.Bindings.FirstOrDefault(b => b is KeyboardBinding k && k.Shift);
			if (unasked != null) Pair(doc, Loc.T("guidance.shortcuts.destroy_unasked"), unasked.DisplayName);

			Section(doc, texts.buildingsText, InputManager.KeyOf("settlement.tools.copy"), InputManager.KeyOf(BuildTools.Move),
				InputManager.KeyOf(BuildTools.Rotate), InputManager.KeyOf(BuildTools.Mirror),
				InputManager.KeyOf("settlement.tools.workplaceNext"), InputManager.KeyOf("settlement.tools.workplacePrevious"));
			// The game's overlays, and what else is read or done on the building under the cursor.
			foreach (string key in new[] { "settlement.tools.sleep", RangeGuide.ActionKey, "settlement.tools.workerSummary", "settlement.tools.blight",
				"settlement.tools.blightJump", "settlement.tools.engines", "settlement.tools.enginesJump", "settlement.tools.enginesStop" }) Pressed(doc, key);
			// Corruption's button in the HUD: the game reads the held Shift itself (StatusStop).
			Pair(doc, Loc.T("guidance.shortcuts.engines_all"), Loc.T("guidance.shortcuts.corruption", new {
				keys = new KeyboardBinding(UnityEngine.InputSystem.Key.Enter, shift: true).DisplayName, stop = Loc.T("settlement.status.name") }));

			Section(doc, texts.panelsText, InputManager.KeyOf("settlement.go.recipes"), InputManager.KeyOf("settlement.go.orders"),
				InputManager.KeyOf("settlement.go.routes"), InputManager.KeyOf("settlement.go.consumption"), InputManager.KeyOf("settlement.go.trends"),
				Held("settlement.tools.workerAddAll", "settlement.tools.workerAdd"));
			string all = Held("settlement.tools.priority.raiseAll", "settlement.tools.priority.raise");
			if (all != null) doc.Line(Loc.T("guidance.shortcuts.hold.all", new { key = all }));
			string limit = Held("settlement.tools.priority.highest", "settlement.tools.priority.raise");
			if (limit != null) doc.Line(Loc.T("guidance.shortcuts.hold.limit", new { key = limit }));
			doc.Line(Loc.T("guidance.shortcuts.hold.large", new { key = Loc.T("common.key.shift") }));
			doc.Line(Loc.T("guidance.shortcuts.hold.five", new { key = Loc.T("common.key.ctrl") }));
		}

		// One of the topic's texts: its heading, then its lines for the keys given, in the game's order.
		// The game's introduction, which names no key, speaks of its options menu and is left out.
		private static void Section(DetailsDoc doc, LocaText text, params string[] keys) {
			foreach (string line in TextUtil.Paragraphs(text.Text))
				if (TextUtil.IsHeading(line)) doc.Heading(line);
			for (int i = 0; i < keys.Length; i++) Line(doc, text, i, keys[i]);
		}

		// The game's lines that name its key number index ("{0}"), with our key there. None without one.
		private static void Line(DetailsDoc doc, LocaText text, int index, string key) {
			if (key == null) return;
			string place = "{" + index + "}";
			foreach (string line in TextUtil.Paragraphs(text.Text))
				// The dash in front of the line is the game's bullet.
				if (line.Contains(place)) doc.Line(line.Replace(place, key).TrimStart('-', '\u2013', '\u2014', ' ', '\u00a0', '\u202f'));
		}

		// One of the mod's own keys, by the name it has in the key list unless another is given.
		private static void Pressed(DetailsDoc doc, string actionKey, string nameKey = null) {
			var action = InputManager.Find(actionKey);
			if (action != null) Pair(doc, nameKey != null ? Loc.T(nameKey) : action.DisplayLabel, InputManager.KeyOf(actionKey));
		}

		private static void Pair(DetailsDoc doc, string name, string keys) => doc.Line(Loc.T("mod.help.line", new { action = name, keys }));

		// The modifier that turns one action's key into another's: Ctrl for Ctrl+Shift+A beside Shift+A.
		// Null when the player's own keys are not related so.
		private static string Held(string moreKey, string plainKey) {
			if (!(First(moreKey) is KeyboardBinding more) || !(First(plainKey) is KeyboardBinding plain)) return null;
			if (more.Key != plain.Key || more.Alt != plain.Alt) return null;
			if (more.Ctrl && !plain.Ctrl && more.Shift == plain.Shift) return Loc.T("common.key.ctrl");
			if (more.Shift && !plain.Shift && more.Ctrl == plain.Ctrl) return Loc.T("common.key.shift");
			return null;
		}

		private static InputBinding First(string actionKey) {
			var action = InputManager.Find(actionKey);
			return action == null || action.Bindings.Count == 0 ? null : action.Bindings[0];
		}

		internal static string Next => InputManager.KeyOf("ui.next");
		internal static string Press => InputManager.KeyOf("ui.activate");
		internal static string Waiting => Loc.T("settlement.waiting.name");
	}
}
