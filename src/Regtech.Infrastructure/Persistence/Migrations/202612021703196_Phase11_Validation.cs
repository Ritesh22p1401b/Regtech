namespace Regtech.Infrastructure.Persistence.Migrations
{
    using System.Data.Entity.Migrations;

    /// <summary>
    /// Phase 11: datasets 13 (LoanSanctions) and 14 (CustomerKyc). No model change; the import CHECK is widened.
    /// </summary>
    public partial class Phase11_Validation : DbMigration
    {
        private const string Rest = " AND Status BETWEEN 1 AND 4 AND FileKind IN (1, 2) AND HeaderRow BETWEEN 1 AND 100 AND Delimiter BETWEEN 1 AND 4 AND DateFormat BETWEEN 1 AND 5 AND RowsAccepted >= 0 AND RowsRejected >= 0 AND RowsAccepted + RowsRejected = RowsRead AND (ExpectedRowCount IS NULL OR ExpectedRowCount >= 0) AND (ExpectedTotal IS NULL OR ExpectedTotalField IS NOT NULL)";

        public override void Up()
        {
            Sql("ALTER TABLE ana.Imports DROP CONSTRAINT CK_AnaImports_Values");
            Sql("ALTER TABLE ana.Imports ADD CONSTRAINT CK_AnaImports_Values CHECK (Number >= 1 AND Dataset BETWEEN 1 AND 14" + Rest + ")");
        }

        public override void Down()
        {
            Sql("ALTER TABLE ana.Imports DROP CONSTRAINT CK_AnaImports_Values");
            Sql("ALTER TABLE ana.Imports ADD CONSTRAINT CK_AnaImports_Values CHECK (Number >= 1 AND Dataset BETWEEN 1 AND 12" + Rest + ")");
        }
    }
}
