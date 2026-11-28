using System;
using System.Collections.Generic;
using System.Linq;

namespace Regtech.Application.Common
{
    /// <summary>
    /// The target does not exist or the caller may not access it. The two cases are deliberately
    /// indistinguishable to callers, to prevent probing for other tenants' identifiers.
    /// </summary>
    public sealed class AccessDeniedException : Exception
    {
        public const string GenericMessage = "The requested item was not found or you do not have access to it.";

        public AccessDeniedException() : base(GenericMessage)
        {
        }
    }

    /// <summary>The request was understood but failed validation; <see cref="Errors"/> are safe to show the user.</summary>
    public sealed class ValidationFailedException : Exception
    {
        public ValidationFailedException(IEnumerable<string> errors)
            : this(errors.ToList())
        {
        }

        private ValidationFailedException(List<string> errors)
            : base(string.Join(" ", errors))
        {
            Errors = errors;
        }

        public ValidationFailedException(string error)
            : this(new List<string> { error })
        {
        }

        public IReadOnlyList<string> Errors { get; }
    }

    /// <summary>The record changed since it was loaded (optimistic concurrency).</summary>
    public sealed class ConcurrencyConflictException : Exception
    {
        public ConcurrencyConflictException()
            : base("This record was changed by someone else. Reload it and try again.")
        {
        }
    }
}
