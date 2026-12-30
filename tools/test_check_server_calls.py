"""Tests of check_server_calls.py: python -m unittest discover -s tools"""
import subprocess
import tempfile
import unittest
from pathlib import Path
from unittest import mock

import check_server_calls as checker

MENU = "src/Zenith.Plugin/Ui/Native/ItemMenu.cs"
OTHER = "src/Zenith.Plugin/Services/Other.cs"


def rules(code, path=OTHER):
    """The rules broken by this code, alone in its file."""
    with mock.patch.object(checker, "REVIEWED", {}), mock.patch.object(checker, "GATEWAYS", {MENU}):
        return {rule for file, _, rule, _ in checker.check({path: code, MENU: checker_files[MENU] if path != MENU else code}) if file == path}


checker_files = {MENU: ""}


class Refused(unittest.TestCase):
    def test_each_member_and_each_class_of_the_catalogue(self):
        for name in checker.NAME_OF:
            self.assertIn("NAME", rules(f"x.{name}(1);"), name)
        for name in [*checker.TYPE_OF, *(start + "Some" for start in checker.TYPE_STARTS)]:
            self.assertIn("TYPE", rules(f"{name} x;"), name)

    def test_an_unknown_call_or_write_through_a_pointer(self):
        for code in ("a->Brand(1);", "a->Brand<int>(1);", "a -> Brand (1);", "A.Instance()->Brand();", "a->B = 1;", "a->B.C |= 2;", "a->B[1] += 2;", "a->B++;"):
            self.assertIn("CALL", rules(code, MENU), code)

    def test_ways_around(self):
        for code in (
            "var f = commands.ProcessCommand;",
            "commands\n    .ProcessCommand(x);",
            "commands./* here */ProcessCommand(x);",
            "commands.@ProcessCommand(x);",
            "commands.Process\\u0043ommand(x);",
            'log.Info($"a {commands.ProcessCommand("/x")} b");',
            'log.Info($@"a "" {commands.ProcessCommand("/x")} b");',
            'log.Info($$"""a {no} {{commands.ProcessCommand("/x")}} b""");',
            'var s = "\\\\"; commands.ProcessCommand(s);',
            "var c = '\"'; commands.ProcessCommand(c);",
            "var c = '\\''; commands.ProcessCommand(c);",
            'var s = @"\\"; commands.ProcessCommand(s);',
            "#region it's here\ncommands.ProcessCommand(x);",
            "(*agent).Brand(1);",
            "delegate* unmanaged<int> f;",
            "Hook<Some> hook;",
            "System.Net.Mail.Some x;",
            "Process.Start(x);",
            'typeof(X).GetMethod("ProcessCommand");',
        ):
            self.assertIn("NAME", rules(code), code)

    def test_the_actions_of_the_menu_from_another_file(self):
        self.assertIn("CALL", rules("manager.UseAction(1);"))
        self.assertIn("CALL", rules("var f = agent.ExecuteEmote;"))

    def test_the_game_from_another_file(self):
        self.assertIn("ACCESS", rules("using FFXIVClientStructs.FFXIV.Client.UI.Agent;"))
        self.assertIn("ACCESS", rules("using A = FFXIVClientStructs.FFXIV.Application.Network.Some;"))

    def test_one_use_more_or_less_than_reviewed(self):
        one = "ActionManager.Instance()->UseAction(1);"
        with mock.patch.object(checker, "REVIEWED", {MENU: {"UseAction": (1, "")}}), mock.patch.object(checker, "GATEWAYS", {MENU}):
            self.assertEqual([], checker.check({MENU: one}))
            self.assertEqual(1, len(checker.check({MENU: one + one})))
            self.assertEqual(1, len(checker.check({MENU: one + "var f = x.UseAction;"})))
            self.assertEqual(1, len(checker.check({MENU: ""})))
            self.assertEqual(1, len(checker.check({})))


class Targets(unittest.TestCase):
    READ = "class A(ITargetManager targets) { object B() => targets.MouseOverTarget is not { } u ? null : u; }"

    def test_the_one_reading_from_its_file(self):
        self.assertEqual(set(), rules(self.READ, checker.TARGETS))
        self.assertEqual({"NAME", "TYPE"}, rules(self.READ))

    def test_nothing_else_there(self):
        for more in ("targets.MouseOverTarget = x;", "targets.FocusTarget = x;", "var t = targets.SoftTarget;"):
            self.assertIn("NAME", rules(self.READ + more, checker.TARGETS), more)
        self.assertIn("TYPE", rules(self.READ + "ITargetManager other;", checker.TARGETS))


class Accepted(unittest.TestCase):
    def test_comments_strings_and_ordinary_code(self):
        for code in (
            "// ProcessCommand", "/* HttpClient\n SendPacket */", "/// <summary>Never RequestVenturesTimers</summary>",
            'var s = "ProcessCommand";', 'var s = @"a ""HttpClient"" b";', 'var s = """ SendPacket "x" """;', 'var s = $"{{SendPacket}} {x}";',
            "string Hook = fish.Hook;", "if (a->B == 1 && a->C >= 2) { }", "var x = a->B;", "x => y;", "open?.Invoke();",
            "using FFXIVClientStructs.FFXIV.Component.GUI;", "commands.AddHandler(x, y);",
        ):
            self.assertEqual(set(), rules(code), code)

    def test_lines_are_kept(self):
        errors = checker.check({OTHER: '/* a\n b */ var s = @"c\nd";\nx.SendPacket();'})
        self.assertIn((OTHER, 4), {(path, line) for path, line, rule, _ in errors if rule == "NAME"})

    def test_the_project_itself(self):
        self.assertEqual([], checker.check(checker.working()))


class Staged(unittest.TestCase):
    def test_reads_what_is_staged_and_not_the_folder(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            file = root / "src" / "É.cs"
            file.parent.mkdir()
            for name, text in (("É.cs", "x.SendPacket();\n"), ("Two.cs", "")):
                (file.parent / name).write_text(text, encoding="utf-8")
            for command in (["init", "-q"], ["add", "."]):
                subprocess.run(["git", *command], cwd=root, check=True, capture_output=True)
            file.write_text("// repaired, but not staged", encoding="utf-8")
            with mock.patch.object(checker, "ROOT", root):
                self.assertEqual({"src/É.cs": "x.SendPacket();", "src/Two.cs": ""}, {p: t.strip() for p, t in checker.staged().items()})


if __name__ == "__main__":
    unittest.main()
