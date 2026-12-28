"""Run after Build.bat to exercise Relic Run as a native executable."""

import subprocess
import tempfile
import unittest
from pathlib import Path


GAME = Path(__file__).with_name("RelicRun.exe")


def play(*commands, cwd=None):
    result = subprocess.run(
        [str(GAME)],
        input="".join(command + "\n" for command in commands).encode("utf-8"),
        cwd=cwd,
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
        timeout=10,
        check=True,
    )
    return result.stdout.decode("utf-8")


class RelicRunTests(unittest.TestCase):
    def test_rules_invalid_and_unusable_potion_cost_no_turn(self):
        output = play("rules", "nonsense", "potion", "quit")
        self.assertIn("RELIC RUN 0.3.0", output)
        self.assertIn("RULES: Defeat all three guardians", output)
        self.assertIn("Unknown command.", output)
        self.assertIn("You cannot use a potion now", output)
        self.assertIn("Guardian counterattacks survived or faced: 0.", output)
        self.assertNotIn("The guardian hits you", output)

    def test_guard_charges_one_attack_without_stacking(self):
        output = play(" G ", "guard", "a", "attack", "", "q")
        self.assertEqual(2, output.count("The guardian hits you for 3 damage."))
        self.assertIn("Your next attack deals 27 damage.", output)
        self.assertIn("You strike for 27 damage!", output)
        self.assertIn("Your next attack deals 19 damage.", output)
        self.assertIn("You strike for 19 damage!", output)
        self.assertIn("Guardian defeated! You earn 100 points.", output)
        self.assertIn("You leave the ruins with 100 points.", output)

    def test_guard_bonus_survives_free_commands_and_potion(self):
        output = play("guard", "map", "rules", "potion", "attack", "quit")
        self.assertEqual(4, output.count("Your next attack deals 27 damage."))
        self.assertIn("You strike for 27 damage!", output)
        self.assertIn("Guardian counterattacks survived or faced: 3.", output)

    def test_potions_heal_and_cannot_be_used_when_exhausted(self):
        output = play("attack", "potion", "attack", "potion", "potion", "quit")
        self.assertEqual(2, output.count("You drink a potion"))
        self.assertIn("You cannot use a potion now", output)
        self.assertIn("Your health=91, potions=0", output)
        self.assertIn("Guardian counterattacks survived or faced: 4.", output)

    def test_map_tracks_defeated_guardians_without_spending_a_turn(self):
        output = play("map", "attack", "attack", "attack", "", "m",
                      "attack", "attack", "attack", "attack", "", "6", "quit")
        maps = output.split("EXPEDITION MAP")[1:]
        self.assertEqual(3, len(maps))
        self.assertIn("[waiting] Stone sentry", maps[0])
        self.assertIn("[waiting] Ember witch", maps[0])
        self.assertIn("[waiting] Moon dragon", maps[0])
        self.assertIn("[cleared] Stone sentry", maps[1])
        self.assertIn("[waiting] Ember witch", maps[1])
        self.assertIn("[cleared] Stone sentry", maps[2])
        self.assertIn("[cleared] Ember witch", maps[2])
        self.assertIn("[waiting] Moon dragon", maps[2])
        self.assertIn("Guardian counterattacks survived or faced: 5.", output)

    def test_journal_appends_without_spending_a_turn(self):
        with tempfile.TemporaryDirectory() as directory:
            output = play("journal", "attack", "j", "quit", cwd=directory)
            journal = Path(directory, "RelicRunJournal.txt")
            self.assertEqual(
                ["Stage=1, health=100, potions=2, score=0",
                 "Stage=1, health=91, potions=2, score=0"],
                journal.read_text(encoding="utf-8").splitlines(),
            )
            self.assertEqual(2, output.count("Expedition journal updated"))
            self.assertIn("Guardian counterattacks survived or faced: 1.", output)

    def test_journal_reports_open_failure(self):
        with tempfile.TemporaryDirectory() as directory:
            Path(directory, "RelicRunJournal.txt").mkdir()
            output = play("7", "quit", cwd=directory)
            self.assertIn("Could not write RelicRunJournal.txt", output)
            self.assertIn("Guardian counterattacks survived or faced: 0.", output)

    def test_log_reads_first_entry_without_spending_a_turn(self):
        with tempfile.TemporaryDirectory() as directory:
            output = play("journal", "attack", "journal", "log", "quit", cwd=directory)
            self.assertIn("First journal entry: Stage=1, health=100, potions=2, score=0", output)
            self.assertIn("Guardian counterattacks survived or faced: 1.", output)

    def test_log_reports_missing_and_empty_journal(self):
        with tempfile.TemporaryDirectory() as directory:
            output = play("l", "quit", cwd=directory)
            self.assertIn("Could not open RelicRunJournal.txt for reading.", output)
            Path(directory, "RelicRunJournal.txt").touch()
            output = play("8", "quit", cwd=directory)
            self.assertIn("The first journal entry is empty or could not be read.", output)
            self.assertIn("Guardian counterattacks survived or faced: 0.", output)

    def test_victory_and_all_rewards(self):
        commands = ["attack"] * 3 + [""] + ["attack"] * 4 + [""] + ["attack"] * 4 + ["", ""]
        output = play(*commands)
        self.assertIn("Guardian treasure available: 0600 points.", output)
        self.assertIn("guardian health=40 (100.0%)", output)
        self.assertIn("guardian health=21 (52.5%)", output)
        self.assertIn("guardian health=55 (100.0%)", output)
        self.assertIn("guardian health=70 (100.0%)", output)
        self.assertIn("stone sentry", output)
        self.assertIn("ember witch", output)
        self.assertIn("moon dragon", output)
        self.assertEqual(3, output.count("Guardian defeated!"))
        self.assertIn("Expedition score: 0 -> 100.", output)
        self.assertIn("Expedition score: 100 -> 300.", output)
        self.assertIn("Expedition score: 300 -> 600.", output)
        self.assertIn("VICTORY! The Moon Relic is yours. Score: 600.", output)
        self.assertIn("The moon seal: ☽", output)
        self.assertIn("Its inscription shines:\n☾\n★\n☽\n", output.replace("\r\n", "\n"))
        self.assertIn("Guardian counterattacks survived or faced: 8.", output)
        self.assertNotIn("Input closed.", output)
        self.assertNotIn("DEFEAT!", output)
        self.assertNotIn("You leave the ruins", output)

    def test_defeat(self):
        output = play(*(["guard"] * 34))
        self.assertIn("DEFEAT!", output)
        self.assertIn("Guardian counterattacks survived or faced: 34.", output)
        self.assertNotIn("VICTORY!", output)
        self.assertNotIn("You leave the ruins", output)
        self.assertNotIn("ember witch", output)

    def test_defeat_after_guardian_cleared(self):
        output = play(*(["attack"] * 3 + [""] + ["guard"] * 21))
        self.assertIn("Guardian defeated! You earn 100 points.", output)
        self.assertIn("DEFEAT! The ruins claim another adventurer. Score: 100.", output)
        self.assertIn("Guardian counterattacks survived or faced: 23.", output)
        self.assertNotIn("moon dragon", output)
        self.assertNotIn("VICTORY!", output)
        self.assertNotIn("You leave the ruins", output)

    def test_quit_or_closed_input_after_guardian_cleared(self):
        for commands, closed in ((["quit"], False), ([], True)):
            with self.subTest(closed=closed):
                output = play(*(["attack"] * 3 + [""] + commands))
                self.assertEqual(1, output.count("Guardian defeated!"))
                self.assertIn("ember witch", output)
                self.assertIn("You leave the ruins with 100 points.", output)
                self.assertEqual(closed, "Input closed." in output)
                self.assertNotIn("moon dragon", output)
                self.assertNotIn("VICTORY!", output)
                self.assertNotIn("DEFEAT!", output)

    def test_closed_input_ends_without_spinning(self):
        output = play()
        self.assertIn("Input closed. Your expedition ends here.", output)
        self.assertIn("You leave the ruins with 0 points.", output)
        self.assertNotIn("ember witch", output)
        self.assertNotIn("VICTORY!", output)
        self.assertNotIn("DEFEAT!", output)

    def test_aliases_case_and_whitespace(self):
        output = play("  RuLeS  ", "1", "2", "3", "5")
        self.assertIn("RULES:", output)
        self.assertIn("You strike for 19 damage!", output)
        self.assertIn("The guardian hits you for 3 damage.", output)
        self.assertIn("You drink a potion", output)
        self.assertIn("You leave the ruins", output)


if __name__ == "__main__":
    unittest.main()
