namespace RadOne.Domain.Errors;

public static class ErrorCodes
{
    // شرکت
    public const string CompanyNameRequired = "COMPANY_NAME_REQUIRED";
    public const string CompanyCodeRequired = "COMPANY_CODE_REQUIRED";

    // سال مالی
    public const string FiscalYearRangeInvalid = "FY_RANGE_INVALID";
    public const string OnlyOneActiveFiscalYear = "FY_ONLY_ONE_ACTIVE";
    public const string NoActiveFiscalYear = "FY_NO_ACTIVE";
    public const string CannotCloseInactiveYear = "FY_CANNOT_CLOSE_INACTIVE";
    public const string CannotActivateFromStatus = "FY_CANNOT_ACTIVATE_FROM_STATUS";
    public const string CannotReopenFromStatus = "FY_CANNOT_REOPEN_FROM_STATUS";
    public const string AnotherYearIsActive = "FY_ANOTHER_IS_ACTIVE";
    public const string FiscalYearLabelRequired = "FY_LABEL_REQUIRED";

    // شماره‌گذاری
    public const string NumberingPaddingInvalid = "NUMBERING_PADDING_INVALID";
    public const string NumberingChangeRequiresReason = "NUMBERING_CHANGE_REASON_REQUIRED";
    public const string NumberingChangeRequiresManager = "NUMBERING_CHANGE_REQUIRES_MANAGER";

    // سند
    public const string VoucherNotBalanced = "VOUCHER_NOT_BALANCED";
    public const string VoucherHasNoLines = "VOUCHER_HAS_NO_LINES";
    public const string VoucherLineBothSides = "VOUCHER_LINE_BOTH_SIDES";
    public const string VoucherLineNoSide = "VOUCHER_LINE_NO_SIDE";
    public const string VoucherLineNegative = "VOUCHER_LINE_NEGATIVE";
    public const string VoucherDateOutOfRange = "VOUCHER_DATE_OUT_OF_RANGE";
    public const string VoucherNotInActiveYear = "VOUCHER_NOT_IN_ACTIVE_YEAR";
    public const string VoucherNumberTaken = "VOUCHER_NUMBER_TAKEN";
    public const string VoucherStateInvalid = "VOUCHER_STATE_INVALID";
    public const string VoucherCorrectionNeedsReference = "VOUCHER_CORRECTION_NEEDS_REFERENCE";
    public const string VoucherOnlyDraftDeletable = "VOUCHER_ONLY_DRAFT_DELETABLE";
    public const string VoucherMustBePostedToReconcile = "VOUCHER_MUST_BE_POSTED_TO_RECONCILE";
    public const string VoucherAlreadyHasClosing = "VOUCHER_ALREADY_HAS_CLOSING";
    public const string VoucherAlreadyHasOpening = "VOUCHER_ALREADY_HAS_OPENING";

    // حساب / طرف
    public const string AccountCodeRequired = "ACCOUNT_CODE_REQUIRED";
    public const string AccountNameRequired = "ACCOUNT_NAME_REQUIRED";
    public const string AccountNotLeaf = "ACCOUNT_NOT_LEAF";
    public const string AccountHasVouchers = "ACCOUNT_HAS_VOUCHERS";
    public const string PartyNameRequired = "PARTY_NAME_REQUIRED";

    // عمومی
    public const string NotAuthorized = "NOT_AUTHORIZED";
    public const string InvalidTransition = "INVALID_TRANSITION";
}
