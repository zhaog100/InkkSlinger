using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed partial class UiRoot
{
    private void RunFrameUpdateParticipants(GameTime gameTime)
    {
        Log.Debug("[UiRoot] RunFrameUpdateParticipants entry: gameTime={GameTime}", gameTime.TotalGameTime);

        RefreshActiveUpdateParticipantsIfNeeded();

        var updatedCount = 0;
        Log.Debug("[UiRoot] RunFrameUpdateParticipants: iterating _activeUpdateParticipants count={Count}", _activeUpdateParticipants.Count);

        for (var i = _activeUpdateParticipants.Count - 1; i >= 0; i--)
        {
            var indexedParticipant = _activeUpdateParticipants[i];
            var participant = indexedParticipant.Participant;

            Log.Debug("[UiRoot] RunFrameUpdateParticipants: checking participant index={Index}, IsFrameUpdateActive={IsActive}", i, participant.IsFrameUpdateActive);

            if (!participant.IsFrameUpdateActive)
            {
                Log.Debug("[UiRoot] RunFrameUpdateParticipants: participant at index={Index} IsFrameUpdateActive=false, removing", i);
                _activeUpdateParticipants.RemoveAt(i);
                continue;
            }

            participant.UpdateFromUiRoot(gameTime);
            updatedCount++;
            Log.Debug("[UiRoot] RunFrameUpdateParticipants: updated participant index={Index}, runningCount={RunningCount}", i, updatedCount);
        }

        _lastFrameUpdateParticipantCount = updatedCount;
        Log.Information("[UiRoot] RunFrameUpdateParticipants exit: updatedCount={UpdatedCount}", updatedCount);
    }

    private void RefreshActiveUpdateParticipantsIfNeeded()
    {
        Log.Debug("[UiRoot] RefreshActiveUpdateParticipantsIfNeeded entry: _activeUpdateParticipantsDirty={IsDirty}", _activeUpdateParticipantsDirty);

        if (!_activeUpdateParticipantsDirty)
        {
            Log.Debug("[UiRoot] RefreshActiveUpdateParticipantsIfNeeded: early exit - not dirty");
            return;
        }

        Log.Information("[UiRoot] RefreshActiveUpdateParticipantsIfNeeded: dirty flag set, refreshing participants");

        EnsureVisualIndexCurrent();

        var participants = _visualIndex.UpdateParticipants;
        Log.Debug("[UiRoot] RefreshActiveUpdateParticipantsIfNeeded: got {Count} participants from _visualIndex", participants.Count);

        _activeUpdateParticipants.Clear();
        Log.Debug("[UiRoot] RefreshActiveUpdateParticipantsIfNeeded: cleared _activeUpdateParticipants");

        for (var i = 0; i < participants.Count; i++)
        {
            var indexedParticipant = participants[i];

            Log.Debug("[UiRoot] RefreshActiveUpdateParticipantsIfNeeded: checking participant index={Index}, IsFrameUpdateActive={IsActive}", i, indexedParticipant.Participant.IsFrameUpdateActive);

            if (!indexedParticipant.Participant.IsFrameUpdateActive)
            {
                Log.Debug("[UiRoot] RefreshActiveUpdateParticipantsIfNeeded: skipping inactive participant at index={Index}", i);
                continue;
            }

            _activeUpdateParticipants.Add(indexedParticipant);
            Log.Debug("[UiRoot] RefreshActiveUpdateParticipantsIfNeeded: added participant at index={Index}, _activeUpdateParticipants count={Count}", i, _activeUpdateParticipants.Count);
        }

        _lastFrameUpdateParticipantRefreshCount++;
        Log.Information("[UiRoot] RefreshActiveUpdateParticipantsIfNeeded: refresh complete, refreshCount={RefreshCount}", _lastFrameUpdateParticipantRefreshCount);

        _activeUpdateParticipantsDirty = false;
        Log.Debug("[UiRoot] RefreshActiveUpdateParticipantsIfNeeded: _activeUpdateParticipantsDirty set to false");
    }
}
