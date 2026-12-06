using Mastermind.Core;

namespace Mastermind.WebApp.Services;

// The day's puzzle as stored in the browser. The secret is left out: it follows from the
// date, so storing it would only give an edited save another way to be wrong. Whether the
// code showed from the start is kept, as for a free-play game, so a reload neither reveals
// nor hides it; a save from before the flag existed reads as false.
public sealed record SavedDailyGame(DateOnly Date, CodePeg[][] Guesses, bool RevealSecretFromStart = false);
