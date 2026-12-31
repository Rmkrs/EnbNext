namespace EnbNext.App;

/// <summary>A new graphics device in place of a lost one, with everything on it: the old objects are let go once, each owner on its own,
/// the card is chosen, the device made, and the owners make their objects again. <see cref="DeviceLossRecovery"/> says when.</summary>
/// <param name="suspend">What lets the old device's objects go; one that fails keeps none of the others.</param>
/// <param name="cards">The cards that are there now, by their key and the id that a device is made on.</param>
/// <param name="make">Makes the device on a card (null: the one the system picks) or throws.</param>
/// <param name="resume">The owners on the new device.</param>
internal sealed class GraphicsRemake(Action<Action> contain, Action[] suspend, Func<(string Key, long Id)[]> cards, Action<long?> make, Action resume)
{
    // Once for each loss, and again when the new device went while it was filled.
    private bool _suspended;

    /// <summary>Tries the card that was running and, when any will do, each other one after it. False: that card is not there yet.
    /// <paramref name="taken"/> is the card the device was made on.</summary>
    internal bool Try(string? running, bool anyCard, Action<string?> taken)
    {
        if (!_suspended)
        {
            foreach (var step in suspend) contain(step);
            _suspended = true;
        }
        var there = cards();
        int first = Array.FindIndex(there, c => c.Key == running);
        if (first < 0 && !anyCard) return false;
        if (there.Length == 0) make(null);
        else if (first < 0) first = 0;
        for (int i = 0; i < there.Length; i++)
        {
            // The one that was running, then the others in their order.
            var card = there[i == 0 ? first : i <= first ? i - 1 : i];
            try { make(card.Id); taken(card.Key); break; }
            catch (Exception) when (anyCard && i + 1 < there.Length) { }
        }
        _suspended = false;
        resume();
        return true;
    }
}
