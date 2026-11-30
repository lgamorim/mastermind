using System.Globalization;

using Mastermind.Core;

namespace Mastermind.WebApp.Components;

// How many codes still fit the feedback, as the Coach button shows it and as the
// coach's note announces it. Takes one note per played guess, oldest first, as
// Coach.Review returns them.
internal static class CoachCount
{
    public static string Number(IReadOnlyList<CoachNote> notes) =>
        Remaining(notes).ToString("N0", CultureInfo.InvariantCulture);

    public static string Sentence(IReadOnlyList<CoachNote> notes) => notes switch
    {
        [] => $"{Number(notes)} codes are possible.",
        [.., { CodesRemaining: 1 }] => "1 code still fits the feedback.",
        _ => $"{Number(notes)} codes still fit the feedback.",
    };

    private static int Remaining(IReadOnlyList<CoachNote> notes) =>
        notes.Count > 0 ? notes[^1].CodesRemaining : Coach.TotalCodes;
}
