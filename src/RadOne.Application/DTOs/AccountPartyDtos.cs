using RadOne.Domain.Enums;

namespace RadOne.Application.DTOs;

public record AccountDto(
    long Id,
    long? ParentId,
    string Code,
    string Name,
    string? NameEn,
    AccountType AccountType,
    AccountNature Nature,
    bool IsLeaf,
    bool IsActive,
    int SortOrder,
    IReadOnlyList<AccountDto> Children);

public record CreateAccountRequest(
    long CompanyId,
    long? ParentId,
    string Code,
    string Name,
    AccountType AccountType,
    AccountNature Nature,
    string? NameEn = null);

public record UpdateAccountRequest(
    long Id,
    string Name,
    string? NameEn);

public record PartyDto(
    long Id,
    string? Code,
    string Name,
    PartyType PartyType,
    string? EconomicCode,
    string? Phone,
    string? Address,
    long? DefaultAccountId,
    bool IsActive);

public record CreatePartyRequest(
    long CompanyId,
    string Name,
    PartyType PartyType = PartyType.Other,
    string? Code = null,
    string? EconomicCode = null,
    string? Phone = null,
    string? Address = null,
    long? DefaultAccountId = null);

public record UpdatePartyRequest(
    long Id,
    string Name,
    PartyType PartyType,
    string? EconomicCode,
    string? Phone,
    string? Address,
    long? DefaultAccountId);
