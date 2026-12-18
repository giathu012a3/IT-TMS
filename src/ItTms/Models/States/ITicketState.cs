namespace ItTms.Models.States;

/// <summary>
/// Giao diện hợp đồng đại diện cho một trạng thái trong vòng đời của Ticket (GoF State Pattern).
/// </summary>
public interface ITicketState
{
    int StatusId { get; }
    string Name { get; }
    string DisplayLabel { get; }
    bool CanComment { get; }

    Result Assign(User staff, User? leader = null);
    Result Assign(int staffId, int leaderId);

    Result Reassign(User staff, User? leader = null);
    Result Reassign(int staffId, int leaderId);

    Result StartProgress(User? staff = null);
    Result StartProgress(int staffId);

    Result HoldForInfo(string reason, User? staff = null);
    Result HoldForInfo(string reason, int staffId);

    Result Escalate(string reason, int staffId);

    Result Resolve(int staffId, ResolutionCode resolutionCode, string resolutionNote);
    Result Resolve(User? staff = null);
    Result Resolve(int staffId);

    Result Close(Feedback feedback, User? user = null);
    Result Close(int userId);
    Result AutoClose(DateTime now);

    Result Reopen(string reason, User? user = null);
    Result Reopen(int userId);

    Result Reject(string reason, User? leader = null);
    Result Reject(string reason, int leaderId);
}
