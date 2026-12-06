# Mastermind

<!-- The .NET badge's version, in its text and its alt text, follows TargetFramework in Directory.Build.props: change them together. -->
[![CI](https://github.com/lgamorim/mastermind/actions/workflows/ci.yml/badge.svg?branch=master)](https://github.com/lgamorim/mastermind/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![.NET 10.0](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)

_My implementation in .NET/C# of the Mastermind board game._

**[Play the web version in your browser](https://lgamorim.github.io/mastermind/)**, no install needed.

In both the web and console versions, the **computer is the Code Maker** and **you are the Code Breaker**. The computer picks a secret code and your goal is to break it within the allowed number of guesses.

## Rules

- The secret code is made up of **4 colored pegs**, arranged in a specific order.
- There are **6 colors** to choose from: **Red**, **Blue**, **Yellow**, **Green**, **White**, and **Black**.
- Colors **may repeat** within the code, and any color can appear in any position.
- You have **10 guesses** to crack the code.

After each guess, the Code Maker gives you feedback using small key pegs:

- A **Black** key peg — one of your pegs is the **right color in the right position**.
- A **White** key peg — one of your pegs is the **right color but in the wrong position**.
- **No** key peg — that color is not in the secret code (or not in the remaining unmatched positions).

The feedback tells you *how many* pegs are correct, but **not which ones**. Each peg in the secret code earns at most one key peg, so colors are never counted twice.

You **win** the moment a guess earns **4 black key pegs** (the exact code in the exact order). If you use up all 10 guesses without doing so, the **Code Maker wins** and the secret code is revealed.

## How to play

There are two versions of the game: a **web app** and a **console app**. Both follow the same rules.

### Web app

Play it [online](https://lgamorim.github.io/mastermind/), or build and run the web app locally:

```
dotnet run --project src/Mastermind.WebApp
```

Then open the printed localhost URL in your browser.

1. The board opens ready to play: the Code Maker has already locked in a secret code behind the shield at the top. Click **New Game** at any time to start over with a new code.
2. Fill the four peg holes in the active row with colored pegs from the palette at the bottom: **drag** a peg onto a hole, or **tap** (or click) a color and then each hole it goes in. The color stays picked until you tap it again, so filling a row takes one tap per hole. With no color picked, tapping a filled hole clears it.
3. Once all four holes are filled, click **Submit** to lock in your guess.
4. The Code Maker responds with key pegs (black and white dots) on the right side of the row. Use that feedback to refine your next guess.
5. Keep guessing until you crack the code or exhaust all 10 attempts. If you run out, the secret code is revealed.

Click **?** beside **Coach** for a short guide in the game itself: the rules with a worked example of the feedback, the mode on screen (any other mode is a click away), and the coach.

Your game is saved in the browser after every guess, so reloading the page or coming back later picks it up where you left off. Pegs placed but not yet submitted are not saved. **New Game** replaces the saved game. If the browser won't store anything, for example in some private windows or when its storage is full, you can still play, but the game isn't saved. Tabs open on the game share one saved game and one set of statistics. A move in one tab shows up in the others.

Below the board, **Statistics** tracks your games in the same browser: games played, win rate, your current and best winning streaks, and a chart of how many guesses each win took. Starting a new game while one with guesses is still in progress counts as a loss. Games played in debug mode are not counted. Use **Hide statistics** under the board to collapse the panel, and **Show statistics** to bring it back.

The page opens in **Classic** (light) or **Game night** (dark) to match your device. To choose for yourself, click **Theme** at the foot of the page and pick a theme from the menu; each one shows a swatch of its colors, and the browser remembers your choice. Classic and Game night share the wine-red board; **Walnut** sets a wooden board on warm paper, like a 1970s family game played by daylight; **Black plastic** is the stark set, a black board and grey shield with no color but the pegs'; **Travel** is the bright plastic set for the road, a purple board and white shield on lavender; **Electronic** is the handheld version, a black bezel in a grey case with red seven-segment row numbers and red lights for black key pegs; **High contrast** is for low vision, black on white around a black board, with every hole and peg ringed in white and a letter on each peg (R, B, Y, G, W, and K for black).

The web version runs in current browsers: Chrome and Edge 123 or later, Firefox 120 or later, and Safari 17.5 or later. Older browsers still run it, but in light colors only, so **Game night** looks like **Classic** there.

#### Daily puzzle (web app)

Switch from **Free play** to **Daily** above the board to play the day's puzzle: the same secret code for everyone on the same calendar date, with a new one at your local midnight. Each day's puzzle can be played once, so there's no **New Game** on the daily board. The puzzles are numbered from the first one. Today's number shows when you hover over **Daily**, and screen readers announce it with the button. Once the puzzle ends, the number heads the result and the share text, so on a touch screen that's where you first see it. Your progress is saved separately, so you can switch back to your free-play game at any time and return. When it ends, **Share result** copies a spoiler-free summary built only from the feedback, ready to paste into a chat:

```
Mastermind Daily #12 4/10

🟩🟨⬛⬛
🟩🟩🟨⬛
🟩🟩🟩🟨
🟩🟩🟩🟩

🟩 right color, right place
🟨 right color, wrong place
```

If the browser doesn't allow copying, the text is shown for you to copy yourself. Daily games don't count toward the free-play statistics.

#### Evil Mastermind (web app)

Switch to **Evil** above the board to play against a Code Maker that never commits to a code. It keeps every code that fits its answers so far and answers each guess in whichever way keeps the most of them, so you win only by narrowing the field to a single code and then guessing it. Its feedback never contradicts itself. If it gets away, the shield shows the code it settled on, which fits every answer it gave. **New Game**, or **Try again** once the game ends, starts a new evil game and never counts against your free-play game. Your evil game is saved separately, and evil games don't count toward your statistics. Switch on **Coach** to watch its button count down the codes it still has to hide behind.

#### Coach (web app)

Click **Coach** above the board for feedback on your deduction. The button then shows how many of the 1,296 possible codes still fit the feedback so far; hover over it for a reminder of what the number counts. If a guess could not have been the code, given what earlier feedback proved, the coach says under the board which earlier guess it contradicts and marks the row's number in amber. The coach never reveals which codes remain, and coached games count toward your statistics. The browser remembers whether you left the coach on.

#### Debug mode (web app)

To play with the secret code visible behind the shield, add `?debug=true` to the URL (`1`, `yes` and `on` work too):

```
http://localhost:5012/?debug=true
```

Debug mode applies to games started after the page loads with it. A game you were already playing, including one restored from a previous visit, keeps the code hidden or shown as it was when it began. To see the code, switch to **Free play** and click **New Game** for a fresh game. The Evil Code Maker never shows a code up front, because it has none.

Debug mode only works in a development build, which `dotnet run` gives you. The [online version](https://lgamorim.github.io/mastermind/) is built with `dotnet publish`, which makes it a production build, and it ignores debug mode.

### Console app

Build and run the console app:

```
dotnet run --project src/Mastermind.ConsoleApp
```

When the game starts:

1. The available colors are listed on screen, and the Code Maker locks in a hidden secret code (`[X] [X] [X] [X]`).
2. At each prompt, type your guess as **4 colors separated by a single space**, for example:

   ```
   Red Blue Green Black
   ```

   Color names are case-insensitive. If you enter the wrong number of colors or an unknown color, you'll be asked to try again (it doesn't cost you a guess).
3. The Code Maker responds with key pegs: `●` for each peg of the right color in the right position, `○` for each right color in the wrong position, or `none`. Use that feedback to refine your next guess.
4. After each guess, the board so far is shown as a table, with each code peg drawn as a colored `●` next to its color name.
5. Keep guessing until you crack the code or run out of your 10 attempts.

Colors appear in terminals that support them. When output is redirected, or the `NO_COLOR` environment variable is set, the game prints plain text, and the color names still say which peg is which. Redirected output on Windows keeps the console's code page, so a program reading it decodes it correctly; if that code page has no `●` and `○`, the game writes `*` and `o` instead and draws the board in ASCII.

Type `/coach` at a guess prompt to turn the coach on or off for the rest of the session. After each guess it prints how many codes still fit the feedback, and warns when a guess could not have been the code given earlier feedback. Typing `/coach` doesn't use up a guess.

#### Evil mode (console app)

Pass the `EVIL` argument to play Evil Mastermind, where the Code Maker never commits to a code:

```
dotnet run --project src/Mastermind.ConsoleApp -- EVIL
```

It keeps every code that fits its answers so far and answers each guess in whichever way keeps the most of them, so you win only by narrowing the field to a single code and then guessing it. Its feedback never contradicts itself, and if you lose, it shows the code it settled on, which fits every answer it gave. Every round in the session is evil, and even `DEBUG` shows no code up front, because there is none.

#### Debug mode (console app)

To play with the secret code revealed on screen (handy for testing), pass the `DEBUG` argument:

```
dotnet run --project src/Mastermind.ConsoleApp -- DEBUG
```
