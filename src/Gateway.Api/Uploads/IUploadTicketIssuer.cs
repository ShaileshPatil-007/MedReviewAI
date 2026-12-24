namespace Gateway.Api.Uploads;

public interface IUploadTicketIssuer
{
    Task<UploadTicket> IssueAsync(UploadTicketRequest request, CancellationToken cancellationToken);
}