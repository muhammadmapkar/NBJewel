-- Role: Adds the table that says which shop each ERP staff account belongs to (SQL mode with several shops).
-- Additive only. Without this table every SQL staff account keeps belonging to the demo shop.
-- One row per account: BusinessId is the shop slug, for example nb-jewel-dubai. Role is owner or staff.
IF OBJECT_ID(N'dbo.BusinessMemberships', N'U') IS NULL
CREATE TABLE dbo.BusinessMemberships (
    UserId nvarchar(450) NOT NULL PRIMARY KEY REFERENCES dbo.AspNetUsers(Id),
    BusinessId nvarchar(40) NOT NULL,
    Role nvarchar(20) NOT NULL CHECK (Role IN (N'owner', N'staff'))
);
