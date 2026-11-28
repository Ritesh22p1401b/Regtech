namespace Regtech.Domain.Entities
{
    /// <summary>
    /// Regulatory category of an auditee, always chosen explicitly by an authorised user and never
    /// inferred from the entity's name. RBI issues separate directions per category, so
    /// commercial-bank rules must not be applied to other categories (see docs/RESEARCH/REGULATORY_RESEARCH.md).
    /// </summary>
    public enum EntityCategory
    {
        CommercialBank = 1,
        SmallFinanceBank = 2,
        PaymentsBank = 3,
        LocalAreaBank = 4,
        UrbanCooperativeBank = 5,
        RegionalRuralBank = 6,
        Nbfc = 7,
        Company = 8,
        Other = 99
    }
}
