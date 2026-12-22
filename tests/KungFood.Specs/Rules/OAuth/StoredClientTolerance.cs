using KungFood.Domain.OAuth;

namespace KungFood.Specs.Rules.OAuth;

public class StoredClientTolerance
{
    [Test]
    [Arguments(ClientMetadataFailure.Unreachable)]
    [Arguments(ClientMetadataFailure.TimedOut)]
    [Arguments(ClientMetadataFailure.BadStatus)]
    public async Task A_stored_client_stands_in_when_its_host_could_not_be_reached_in_time_or_answered_badly(
        ClientMetadataFailure failure
    )
    {
        await Assert.That(ClientMetadataTolerance.StoredClientMayStandIn(failure)).IsTrue();
    }

    [Test]
    [Arguments(ClientMetadataFailure.ClientIdNotAllowed)]
    [Arguments(ClientMetadataFailure.DocumentRefused)]
    [Arguments(ClientMetadataFailure.TooLarge)]
    [Arguments(null)]
    public async Task A_stored_client_does_not_stand_in_when_the_id_is_not_allowed_or_the_document_is_refused(
        ClientMetadataFailure? failure
    )
    {
        await Assert.That(ClientMetadataTolerance.StoredClientMayStandIn(failure)).IsFalse();
    }
}
