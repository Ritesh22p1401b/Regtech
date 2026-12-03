using System;
using System.Collections.Generic;
using Regtech.Domain.Entities;
using Regtech.Domain.Regulatory;

namespace Regtech.Application.Library
{
    /// <summary>
    /// Metadata recorded in docs/RESEARCH/REGULATORY_RESEARCH.md (official RBI/ICAI pages read 2026-11-28).
    /// Imported as Draft only: no clause text, no obligations. A librarian must upload the official file,
    /// and a reviewer must verify clauses and dates before anything is published or applied.
    /// Unknown values are left empty rather than guessed.
    /// </summary>
    internal static class StarterCatalogue
    {
        internal sealed class VersionEntry
        {
            public VersionRequest Request { get; set; }
            public EntityCategory[] Categories { get; set; } = new EntityCategory[0];
            public bool SupersedesPrevious { get; set; }
        }

        internal sealed class Entry
        {
            public DocumentRequest Document { get; set; }
            public VersionEntry[] Versions { get; set; }
        }

        private const string ResearchNote = "From docs/RESEARCH/REGULATORY_RESEARCH.md (RBI HTML page read 2026-11-28; PDF not read). Verify every field against the official PDF before publishing.";

        internal static IEnumerable<Entry> Entries => new[]
        {
            new Entry
            {
                Document = new DocumentRequest
                {
                    Issuer = Issuer.ReserveBankOfIndia,
                    DocumentType = RegulatoryDocumentType.Direction,
                    Title = "Reserve Bank of India (Commercial Banks – Internal Audit Function) Directions, 2026",
                    ReferenceNumber = "RBI/DoS/2026-27/413; DoS.CO.PPG.7/11.01.005/2026-27",
                    JurisdictionCode = "IN",
                    IssuedOn = new DateTime(2026, 7, 31),
                    Notes = "Applies to commercial banks (para 3); excludes Small Finance Banks, Payments Banks and Local Area Banks. Repeals earlier instructions via DoS.CO.PPG.66/11.01.005/2026-27 (list not yet read)."
                },
                Versions = new[]
                {
                    new VersionEntry
                    {
                        Request = new VersionRequest
                        {
                            VersionLabel = "As issued, 31 July 2026",
                            PublicationDate = new DateTime(2026, 7, 31),
                            EffectiveFrom = new DateTime(2026, 7, 31),
                            EffectiveTo = new DateTime(2026, 9, 30),
                            SourceUrl = "https://www.rbi.org.in/Scripts/BS_ViewMasDirections.aspx?id=13640",
                            VerificationNote = ResearchNote + " Commencement: immediately on issue (para 2). The as-issued text must be obtained separately; the RBI page shows the text updated as on 1 October 2026."
                        },
                        Categories = new[] { EntityCategory.CommercialBank }
                    },
                    new VersionEntry
                    {
                        Request = new VersionRequest
                        {
                            VersionLabel = "Updated as on 1 October 2026",
                            EffectiveFrom = new DateTime(2026, 10, 1),
                            SourceUrl = "https://www.rbi.org.in/Scripts/BS_ViewMasDirections.aspx?id=13640",
                            AmendmentReference = "Commercial Banks – Governance Amendment Directions, 2026",
                            VerificationNote = ResearchNote + " The RBI page does not say which paragraphs were substituted."
                        },
                        Categories = new[] { EntityCategory.CommercialBank },
                        SupersedesPrevious = true
                    }
                }
            },
            new Entry
            {
                Document = new DocumentRequest
                {
                    Issuer = Issuer.ReserveBankOfIndia,
                    DocumentType = RegulatoryDocumentType.Direction,
                    Title = "Reserve Bank of India (Commercial Banks – Concurrent Audit) Directions, 2026",
                    ReferenceNumber = "RBI/DoS/2026-27/409; DoS.CO.ARG.3/08.91.021/2026-27",
                    JurisdictionCode = "IN",
                    IssuedOn = new DateTime(2026, 7, 31),
                    Notes = "Same applicability as the IAF Directions: commercial banks; excludes Small Finance Banks, Payments Banks and Local Area Banks."
                },
                Versions = new[]
                {
                    new VersionEntry
                    {
                        Request = new VersionRequest
                        {
                            VersionLabel = "As issued, 31 July 2026",
                            PublicationDate = new DateTime(2026, 7, 31),
                            EffectiveFrom = new DateTime(2026, 7, 31),
                            EffectiveTo = new DateTime(2026, 9, 30),
                            SourceUrl = "https://www.rbi.org.in/Scripts/BS_ViewMasDirections.aspx?id=13644",
                            VerificationNote = ResearchNote + " Commencement: immediately (para 2)."
                        },
                        Categories = new[] { EntityCategory.CommercialBank }
                    },
                    new VersionEntry
                    {
                        Request = new VersionRequest
                        {
                            VersionLabel = "Updated as on 1 October 2026",
                            EffectiveFrom = new DateTime(2026, 10, 1),
                            SourceUrl = "https://www.rbi.org.in/Scripts/BS_ViewMasDirections.aspx?id=13644",
                            AmendmentReference = "Para 13 substituted w.e.f. 1 October 2026",
                            VerificationNote = ResearchNote
                        },
                        Categories = new[] { EntityCategory.CommercialBank },
                        SupersedesPrevious = true
                    }
                }
            },
            new Entry
            {
                Document = new DocumentRequest
                {
                    Issuer = Issuer.ReserveBankOfIndia,
                    DocumentType = RegulatoryDocumentType.Circular,
                    Title = "Repeal circular DoS.CO.PPG.66/11.01.005/2026-27 (title to be confirmed)",
                    ReferenceNumber = "DoS.CO.PPG.66/11.01.005/2026-27",
                    JurisdictionCode = "IN",
                    IssuedOn = new DateTime(2026, 7, 31),
                    Notes = "Referred to by the 2026 Directions as the repeal instrument. The circular itself has not been read: its title, list of repealed instructions, effective date and scope are unknown."
                },
                Versions = new[]
                {
                    new VersionEntry
                    {
                        Request = new VersionRequest
                        {
                            VersionLabel = "As issued, 31 July 2026",
                            PublicationDate = new DateTime(2026, 7, 31),
                            SourceUrl = "https://www.rbi.org.in/scripts/NotificationUser.aspx?Id=13663&Mode=0",
                            VerificationNote = "Not read. Record effective date and scope only from the circular itself."
                        }
                    }
                }
            },
            new Entry
            {
                Document = new DocumentRequest
                {
                    Issuer = Issuer.ReserveBankOfIndia,
                    DocumentType = RegulatoryDocumentType.Circular,
                    Title = "Risk-Based Internal Audit (RBIA) Framework – Strengthening Governance arrangements",
                    ReferenceNumber = "RBI/2020-21/83; DoS.CO.PPG./SEC.04/11.01.005/2020-21",
                    JurisdictionCode = "IN",
                    IssuedOn = new DateTime(2021, 1, 7),
                    Notes = "Current status unconfirmed: repeal depends on the list in DoS.CO.PPG.66/11.01.005/2026-27, and separate 2026 directions exist for other bank categories."
                },
                Versions = new[]
                {
                    new VersionEntry
                    {
                        Request = new VersionRequest
                        {
                            VersionLabel = "As issued, 7 January 2021",
                            PublicationDate = new DateTime(2021, 1, 7),
                            SourceUrl = "https://www.rbi.org.in/scripts/BS_ViewMasCirculardetails.aspx?id=12011",
                            VerificationNote = ResearchNote + " Addressed to SCBs (excluding RRBs), LABs, SFBs and PBs. Effective date not recorded."
                        },
                        Categories = new[] { EntityCategory.CommercialBank, EntityCategory.LocalAreaBank, EntityCategory.SmallFinanceBank, EntityCategory.PaymentsBank }
                    }
                }
            },
            new Entry
            {
                Document = new DocumentRequest
                {
                    Issuer = Issuer.Icai,
                    DocumentType = RegulatoryDocumentType.GuidanceNote,
                    Title = "Guidance Note on Audit of Banks (2025 Edition)",
                    JurisdictionCode = "IN",
                    IssuedOn = new DateTime(2025, 2, 18),
                    Notes = "Professional guidance issued by AASB, ICAI; not stated to be mandatory. Predates the RBI 2026 Directions. ICAI copyright terms have not been read: check them before storing extracts."
                },
                Versions = new[]
                {
                    new VersionEntry
                    {
                        Request = new VersionRequest
                        {
                            VersionLabel = "2025 Edition",
                            PublicationDate = new DateTime(2025, 2, 18),
                            SourceUrl = "https://www.icai.org/post/guidance-note-on-audit-of-banks-2025-edition",
                            VerificationNote = "Guidance, not a regulatory direction. Effective date and scope are not stated on the landing page."
                        }
                    }
                }
            }
        };
    }
}
