using RadOne.Application.DTOs;
using RadOne.Domain.Entities;

namespace RadOne.Application.DTOs;

public record ApprovalLevelDto(
    long Id,
    int LevelNo,
    string Title,
    string? RequiredRole,
    bool IsActive);

public record CreateApprovalLevelRequest(
    long CompanyId,
    int LevelNo,
    string Title,
    string? RequiredRole);

public record ApprovalStepDto(
    int LevelNo,
    string Title,
    string? RequiredRole,
    string Status,
    string? ActorName,
    DateTimeOffset? ActionAt,
    string? Comment);

public record ApprovalFlowDto(
    long Id,
    long VoucherId,
    string VoucherNoText,
    string State,
    string? RejectReason,
    IReadOnlyList<ApprovalStepDto> Steps,
    bool CanApprove,
    bool CanReject);

public record ApprovalActionRequest(
    long VoucherId,
    long ActorUserId,
    string? ActorRole,
    string? Comment);
