# Relic Run 0.3.0

A small, deterministic, turn-based console adventure written in Puma. Defeat the stone sentry, ember witch, and moon dragon to claim the Moon Relic!

## Build and play

Install the current Puma compiler and standard library as described in [INSTALL.md](../../INSTALL.md). Set `PUMA_STDLIB_ROOT` to the installed standard-library root. From an **x64 Visual Studio developer command prompt**, with the current `puma` executable and `clang++` on `PATH`, run:

```cmd
cd ExampleCode\FullFeatureGameExample
Build.bat
RelicRun.exe
```

`Build.bat` generates C++ and compiles the separate Puma files into one executable. It stops if any compilation fails. Generated files and the executable are ignored by Git. Run it from a command prompt rather than double-clicking it so that any errors remain visible.

### Troubleshooting an older compiler

A normal compiler build does not update the installed `puma` executable. An older installation can fail on the game's `PumaFile.Text` journal code, even when its version number matches the current compiler. Run `where puma` to see which executable comes first on `PATH`.

To build and use the compiler from this checkout without changing the installed compiler, run these commands from the repository root in an x64 Visual Studio developer command prompt:

```cmd
dotnet build Puma.csproj -c Debug
set "PATH=%CD%\bin\Debug\net10.0\win-x64;%PATH%"
where puma
cd ExampleCode\FullFeatureGameExample
Build.bat
```

The first result from `where puma` should be this checkout's `bin\Debug\net10.0\win-x64\Puma.exe`. The PATH change applies only to that command prompt. The compiler still needs `PUMA_STDLIB_ROOT`, the installed standard-library headers and libraries, and `clang++` as described above. Alternatively, publish the current compiler using [INSTALL.md](../../INSTALL.md) to update the installation. If the build fails, check the compiler errors above the final failure message; an executable left from an earlier build does not mean the latest build succeeded.

## How to play

Type a command and press Enter. Commands ignore case and surrounding spaces. Type `rules`, `r`, or `4` at any prompt to see the rules in the game.

- `attack` / `a` / `1`: deal 18 damage against the witch, or 19 against the sentry and dragon.
- `guard` / `g` / `2`: reduce this turn's hit to one third, rounded down, and add 8 damage to your next attack. Multiple guards do not stack; the bonus remains until you attack.
- `potion` / `p` / `3`: restore 35 health up to the maximum of 100. You start with two. A potion cannot be used at full health or when none remain.
- `rules` / `r` / `4`: show the rules without spending a turn.
- `quit` / `q` / `5`: leave with your current score. End-of-file also ends the game.
- `map` / `m` / `6`: show which guardians have been defeated, without spending a turn.
- `journal` / `j` / `7`: append your current status to `RelicRunJournal.txt` in the current directory, without spending a turn. This is a log, not a save game; errors are reported in the game.
- `log` / `l` / `8`: read the first journal entry without spending a turn. The game reports missing or empty files.

An attack, guard, or used potion spends a turn; a surviving guardian immediately attacks. Invalid commands and unusable potions are free. Defeating a guardian earns 100, 200, or 300 points; defeat all three to win. Your health and potions carry between encounters. The status display shows the guardian's remaining health percentage and your next attack's damage.

## Source tour

- `RelicRun.puma`: program entry point, enum commands, a battle-rules record, turn loop, rules, and encounter announcements.
- `CombatMath.puma`: an imported module with the damage calculation, called through a namespace alias.
- `Vitality.puma`: shared health behavior as a trait.
- `Adventurer.puma` and `Hero.puma`: an object inheriting a trait, a derived object, and the hero's potion behavior.
- `Guardian.puma`: another object using the health trait.
- `Expedition.puma`: a value type that holds the score.
- `GameSupport.h`: native input and a fixed reward array. The small input adapter distinguishes end-of-file from an empty line; `PumaConsole.ReadLn()` alone does not expose that distinction. It also demonstrates importing a C++ header, iterating a native range, and indexing it.

The game exercises sections, module imports and aliases, enums, records, properties, functions with a constant parameter and default argument, object and value types, value-copy snapshots, inheritance and method overriding, traits, method calls, numeric and Boolean values, sized integers, floating-point casts, binary, octal and hexadecimal literals, a Unicode character literal, a verbatim string, arithmetic, bitwise operators and compound assignment, comparisons and logical operators, conditional expressions, `if`/`else`, `while`, `repeat`, `break`, `continue`, `for`/`in` over both a native range and Unicode characters, `match`/`when`, returns, and string interpolation including integer and floating-point formatting. It is a runnable example, not an exhaustive compiler conformance suite: other supported syntax and library features are demonstrated in the [alpha examples](../README.md) and compiler tests.

The journal uses `PumaFile.Text.Open`, `WriteLn`, `ReadLn`, and `Close`; it requires a compiler built from the current source containing the `PumaFile.Text` import support. It appends to the journal only when requested and cannot restore a game. `ReadLn` does not distinguish an empty first line from a read failure, so the game reports both possibilities.

### Coverage boundaries

This game does not yet use every supported feature. For example, the separate `StringFormatting` and `NumericExpressions` examples exercise additional numeric format codes and operators not used here. Some constructs accepted by the parser also lack native support suitable for inclusion: the current `has` code-generation tests expect `null` and `typeof` expressions, while the `error` statement is emitted as a comment. See `Puma.Tests/ControlFlowExpressionTest.cs` and `Puma.Tests/CallExpressionTest.cs`. These tests establish generated text, not a working native implementation; do not infer language conformance from their parser acceptance.

## Automated playthroughs

After building, run from this directory (Python 3 is needed only for these checks):

```cmd
python test_game.py -v
```

The tests exercise victory, defeat, rules, map progress, journal append, read and failure, guarding, potion use and exhaustion, input aliases, invalid input, quitting, and end-of-file.
