using System;
using Regtech.Domain.Entities;

namespace Regtech.Domain.Regulatory
{
    public enum Issuer
    {
        ReserveBankOfIndia = 1,
        Icai = 2,
        Other = 99
    }

    public enum RegulatoryDocumentType
    {
        Direction = 1,
        MasterDirection = 2,
        Circular = 3,
        MasterCircular = 4,
        Notification = 5,
        GuidanceNote = 6,
        Other = 99
    }

    /// <summary>Our record's review state (not the legal status, which is derived from dates).</summary>
    public enum VersionStatus
    {
        Draft = 1,
        Published = 2
    }

    public enum ExtractionStatus
    {
        NotStarted = 0,
        Extracted = 1,
        NoTextLayer = 2,
        Failed = 3
    }

    /// <summary>A regulatory instrument (for example an RBI Direction). Its text lives in versions.</summary>
    public class RegulatoryDocument
    {
        public const int TitleMaxLength = 400;
        public const int ReferenceMaxLength = 300;
        public const int UrlMaxLength = 1000;
        public const int TextMaxLength = 4000;

        public Guid Id { get; set; }
        public Issuer Issuer { get; set; }
        public RegulatoryDocumentType DocumentType { get; set; }
        public string Title { get; set; }
        public string ReferenceNumber { get; set; }
        public string JurisdictionCode { get; set; }
        public DateTime? IssuedOn { get; set; }

        /// <summary>Date from which the document no longer applies, as stated by the repealing instrument.</summary>
        public DateTime? RepealedOn { get; set; }
        public string RepealReference { get; set; }
        public string RepealSourceUrl { get; set; }

        public string Notes { get; set; }
        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public DateTime? UpdatedUtc { get; set; }
        public string UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }

    /// <summary>One text of a document, with its own effective dates and entity scope.</summary>
    public class DocumentVersion
    {
        public const int LabelMaxLength = 200;
        public const int FileNameMaxLength = 260;
        public const int StoredNameMaxLength = 100;
        public const int ContentTypeMaxLength = 100;

        public Guid Id { get; set; }
        public Guid DocumentId { get; set; }
        public string VersionLabel { get; set; }
        public DateTime? PublicationDate { get; set; }
        public DateTime? EffectiveFrom { get; set; }
        public DateTime? EffectiveTo { get; set; }
        public string SourceUrl { get; set; }
        public string AmendmentReference { get; set; }
        public Guid? SupersedesVersionId { get; set; }
        public string VerificationNote { get; set; }
        public VersionStatus Status { get; set; }
        public DateTime? PublishedUtc { get; set; }
        public string PublishedByUserId { get; set; }

        public string OriginalFileName { get; set; }
        public string StoredFileName { get; set; }
        public string ContentType { get; set; }
        public long? FileSizeBytes { get; set; }
        public string FileSha256 { get; set; }
        public ExtractionStatus ExtractionStatus { get; set; }
        public int? PageCount { get; set; }
        public DateTime? ExtractedUtc { get; set; }

        public DateTime CreatedUtc { get; set; }
        public string CreatedByUserId { get; set; }
        public DateTime? UpdatedUtc { get; set; }
        public string UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; }
    }

    public class VersionEntityScope
    {
        public Guid VersionId { get; set; }
        public EntityCategory Category { get; set; }
    }

    public class VersionPage
    {
        public Guid VersionId { get; set; }
        public int PageNumber { get; set; }
        public string Text { get; set; }
    }
}
