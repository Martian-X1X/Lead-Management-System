namespace LeadManagement.Domain.Enums;

public enum LeadStatus
{
    New = 0,
    Contacted = 1,
    Qualified = 2,
    Closed = 3
}

public enum LeadSource
{
    Website = 0,
    Referral = 1,
    LinkedIn = 2,
    Email = 3,
    Phone = 4,
    Other = 5
}

public enum LeadCategory
{
    Cold = 0,
    Warm = 1,
    Hot = 2
}
