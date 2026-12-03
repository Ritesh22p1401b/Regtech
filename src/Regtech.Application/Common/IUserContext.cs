namespace Regtech.Application.Common
{
    /// <summary>
    /// The authenticated caller. Only the identity is taken from the caller; roles and memberships are
    /// always read from the database, so revocation takes effect immediately.
    /// </summary>
    public interface IUserContext
    {
        /// <summary>Identity user id, or null when anonymous.</summary>
        string UserId { get; }
    }

    public sealed class FixedUserContext : IUserContext
    {
        public FixedUserContext(string userId)
        {
            UserId = userId;
        }

        public string UserId { get; }
    }
}
