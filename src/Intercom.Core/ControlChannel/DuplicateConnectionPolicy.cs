using Intercom.Identity;

namespace Intercom.ControlChannel;

/// <summary>
/// Decides which connection survives when two exist for the same approved peer
/// (ADR-0001: never a duplicate logical channel). Both PCs must reach the same
/// answer without another message, or each closes the connection that the other
/// one kept.
/// </summary>
internal static class DuplicateConnectionPolicy
{
    internal static bool ShouldReplace(SpkiPin local, SpkiPin remote, bool existingInitiatedLocally, bool candidateInitiatedLocally)
    {
        // A peer dials only when it has no connection. A second inbound
        // connection thus means that the first one is dead on its side.
        if (existingInitiatedLocally == candidateInitiatedLocally) return !candidateInitiatedLocally;

        var localInitiates = TieBreak.Resolve(local, remote) == TieBreakRole.InitiateAsClient;
        return candidateInitiatedLocally == localInitiates;
    }
}
