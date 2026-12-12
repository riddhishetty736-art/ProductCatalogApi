-- Schema + sample data for the Product Catalog API.
-- The app runs this file automatically on startup (batches are separated by GO),
-- but you can also run it by hand in SSMS / Azure Data Studio.

IF OBJECT_ID(N'dbo.Products', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Products (
        Id        INT IDENTITY(1,1) CONSTRAINT PK_Products PRIMARY KEY,
        Name      NVARCHAR(100) NOT NULL,
        Category  NVARCHAR(50)  NOT NULL,
        Price     DECIMAL(10,2) NOT NULL CONSTRAINT CK_Products_Price CHECK (Price >= 0),
        Stock     INT           NOT NULL CONSTRAINT CK_Products_Stock CHECK (Stock >= 0),
        CreatedAt DATETIME2     NOT NULL CONSTRAINT DF_Products_CreatedAt DEFAULT SYSUTCDATETIME()
    );
END
GO

IF OBJECT_ID(N'dbo.Orders', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Orders (
        Id           INT IDENTITY(1,1) CONSTRAINT PK_Orders PRIMARY KEY,
        CustomerName NVARCHAR(100) NOT NULL,
        TotalAmount  DECIMAL(12,2) NOT NULL,
        OrderDate    DATETIME2     NOT NULL CONSTRAINT DF_Orders_OrderDate DEFAULT SYSUTCDATETIME()
    );
END
GO

IF OBJECT_ID(N'dbo.OrderItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.OrderItems (
        Id        INT IDENTITY(1,1) CONSTRAINT PK_OrderItems PRIMARY KEY,
        OrderId   INT NOT NULL CONSTRAINT FK_OrderItems_Orders   FOREIGN KEY REFERENCES dbo.Orders(Id),
        ProductId INT NOT NULL CONSTRAINT FK_OrderItems_Products FOREIGN KEY REFERENCES dbo.Products(Id),
        Quantity  INT NOT NULL CONSTRAINT CK_OrderItems_Quantity CHECK (Quantity > 0),
        UnitPrice DECIMAL(10,2) NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Products)
BEGIN
    INSERT INTO dbo.Products (Name, Category, Price, Stock) VALUES
        (N'Wireless Mouse',        N'Electronics', 799.00,  50),
        (N'Mechanical Keyboard',   N'Electronics', 3499.00, 25),
        (N'USB-C Hub',             N'Electronics', 1599.00,  8),
        (N'Notebook A5 (Pack of 5)', N'Stationery', 249.00, 120),
        (N'Gel Pen Set',           N'Stationery',  149.00,   6),
        (N'Desk Lamp',             N'Home Office', 1299.00, 30),
        (N'Ergonomic Chair',       N'Home Office', 8999.00,  5),
        (N'Water Bottle 1L',       N'Lifestyle',   399.00,  75);
END
GO
