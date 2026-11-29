# clicker demo

Setup: Run this command in project folder 

    dotnet run --project clicker

## How to play
- **Money button (middle):** +points and a click sound.
- **Upgrade button (bottom left):** upgrade, +1 points per click. Costs `10 * 1.5^level`.
- **Auto clicker button (bottom right):** auto clicker, 5 purchases total. The pips above it show the level.

| Purchase | Cost | Auto click every |
|---|---|---|
| 1 | 500  | 5 s |
| 2 | 1000 | 4 s |
| 3 | 2000 | 3 s |
| 4 | 4000 | 2 s |
| 5 | 8000 | 1 s (MAX, button turns gold) |

Button colors: normal, darker = held down, grey = can't afford yet, gold = maxed.
There is no text renderer yet, so points / costs are shown in the **window title**.

All numbers are constants at the top of `clicker/Clicker.cs`.

## Assets (put in `clicker/resources/`)
| File | What |
|---|---|
| `click.wav` | short click sound |
| `button_click.png` | big button, 2 frames side by side: normal, pressed |
| `button_upgrade.png` | 4 frames side by side: normal, pressed, can't afford, maxed |
| `button_auto.png` | 4 frames side by side: normal, pressed, can't afford, maxed |
| `pip.png` | 2 frames side by side: off, on |

Frames are equal width, left to right. Any image size works.
