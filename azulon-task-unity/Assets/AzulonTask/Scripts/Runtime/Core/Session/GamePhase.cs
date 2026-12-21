namespace AzulonTask.Session
{
    /// <summary>The steps of one delivery. The world view animates the transitions; the session owns the rules.</summary>
    public enum GamePhase
    {
        /// <summary>The van drives up to the next house. Input is off.</summary>
        Arriving = 0,

        /// <summary>The roof is open; the player moves items between the pile and the van.</summary>
        Packing = 1,

        /// <summary>The van is paid and drives away.</summary>
        Departing = 2,

        /// <summary>Between houses: the receipt is shown and upgrades can be bought.</summary>
        Summary = 3,
    }
}
