-- Shop: база даних магазину (лабораторні роботи №1–2, практичні №2–3). Повний скрипт створення з нуля.
-- Виконання: sqlcmd -S localhost,1433 -U sa -P <пароль> -C -f 65001 -i shop.sql

IF DB_ID(N'Shop') IS NULL CREATE DATABASE Shop COLLATE Ukrainian_CI_AS;
GO

USE Shop;
GO

CREATE TABLE Departments (
    DEPT_ID decimal(4,0) NOT NULL,
    NAME varchar(20) NULL,
    INFO varchar(40) NULL,
    CONSTRAINT pk_DEPT_ID PRIMARY KEY CLUSTERED (DEPT_ID)
);
GO

CREATE TABLE Workers (
    WORKERS_ID int NOT NULL,
    NAME varchar(20) NULL,
    ADDRESS varchar(40) NULL,
    DEPT_ID decimal(4,0) NULL,
    INFORMATION nvarchar(20) NULL,
    CONSTRAINT pk_WORKERS_ID PRIMARY KEY CLUSTERED (WORKERS_ID),
    CONSTRAINT fk_Workers_Departments FOREIGN KEY (DEPT_ID) REFERENCES Departments (DEPT_ID)
);
GO

CREATE TABLE Goods (
    GOOD_ID int NOT NULL,
    NAME varchar(20) NULL,
    PRICE float NULL,
    QUANTITY int NULL,
    PRODUCER varchar(20) NULL,
    DEPT_ID decimal(4,0) NULL,
    DESCRIPTION nvarchar(50) NULL,
    CONSTRAINT pk_GOOD_ID PRIMARY KEY CLUSTERED (GOOD_ID),
    CONSTRAINT fk_Goods_Departments FOREIGN KEY (DEPT_ID) REFERENCES Departments (DEPT_ID)
);
GO

CREATE TABLE Sales (
    SALE_ID int NOT NULL,
    CHECK_NO int NOT NULL,
    GOOD_ID int NOT NULL,
    DATE_SALE date NOT NULL,
    QUANTITY int NULL,
    CONSTRAINT pk_SALE_ID PRIMARY KEY CLUSTERED (SALE_ID),
    CONSTRAINT fk_Sales_Goods FOREIGN KEY (GOOD_ID) REFERENCES Goods (GOOD_ID)
);
GO

INSERT INTO Departments (DEPT_ID, NAME, INFO) VALUES
(1, 'Продукти', NULL), (2, 'Електроніка', 'Побутова електроніка'), (3, 'Одяг', NULL),
(4, 'Канцтовари', NULL), (5, 'Іграшки', NULL);
GO

INSERT INTO Workers (WORKERS_ID, NAME, ADDRESS, DEPT_ID, INFORMATION) VALUES
(1, 'Іваненко І.І.', 'м. Харків, вул. Сумська, 1', 1, 'Manager'),
(2, 'Петренко П.П.', 'м. Харків, вул. Пушкінська, 5', 1, 'Seller'),
(3, 'Сидоренко С.С.', 'м. Київ, вул. Хрещатик, 10', 2, 'Manager'),
(4, 'Коваль О.В.', 'м. Львів, вул. Зелена, 3', 2, 'Seller'),
(5, 'Бондар М.Ю.', 'м. Харків, вул. Клочківська, 7', 3, 'Manager'),
(6, 'Мельник Т.А.', 'м. Одеса, вул. Дерибасівська, 2', 4, 'Seller');
GO

INSERT INTO Goods (GOOD_ID, NAME, PRICE, QUANTITY, PRODUCER, DEPT_ID, DESCRIPTION) VALUES
(1, 'Молоко', 32.5, 100, 'Галичина', 1, N'Молоко 2,5%'),
(2, 'Хліб', 18, 200, 'Хлібозавод', 1, N'Хліб пшеничний'),
(3, 'Батон', 18, 150, 'Хлібозавод', 1, N'Батон нарізний'),
(4, 'Сир', 120, 50, 'Галичина', 1, N'Сир твердий'),
(5, 'Телефон', 8999, 20, 'Samsung', 2, N'Смартфон'),
(6, 'Навушники', 1299, 40, 'Sony', 2, N'Бездротові'),
(7, 'Футболка', 450, 60, 'Nike', 3, N'Бавовна'),
(8, 'Зошит', 25, 300, 'Школяр', 4, N'Зошит 48 арк.');
GO

INSERT INTO Sales (SALE_ID, CHECK_NO, GOOD_ID, DATE_SALE, QUANTITY) VALUES
(1, 1001, 1, '2026-12-10', 2), (2, 1001, 2, '2026-12-10', 1), (3, 1001, 3, '2026-12-10', 1),
(4, 1002, 4, '2026-12-11', 1), (5, 1003, 5, '2026-12-10', 1), (6, 1003, 6, '2026-12-10', 2),
(7, 1004, 7, '2026-12-12', 1), (8, 1005, 8, '2026-12-12', 5), (9, 1006, 1, '2026-12-11', 3);
GO

ALTER TABLE dbo.Goods ALTER COLUMN DESCRIPTION nvarchar(500) NULL;
GO

CREATE TABLE dbo.SalesLogs
(
    Id int NOT NULL IDENTITY(1, 1),
    SaleId int NOT NULL,
    ModifyDate datetime NOT NULL,
    CONSTRAINT PK_SALELOGS PRIMARY KEY (Id)
);
GO

CREATE TABLE dbo.GoodsAttemptLogs
(
    Id int NOT NULL IDENTITY(1, 1),
    AttemptDate datetime NOT NULL,
    LoginName nvarchar(128) NOT NULL,
    RowsCount int NOT NULL,
    CONSTRAINT PK_GOODSATTEMPTLOGS PRIMARY KEY (Id)
);
GO

CREATE TRIGGER tr_SalesLoging
ON dbo.Sales
AFTER UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO dbo.SalesLogs (SaleId, ModifyDate)
    SELECT SALE_ID, GETDATE() FROM inserted;
END;
GO

CREATE TRIGGER createOrdersTrigger
ON dbo.Goods
INSTEAD OF INSERT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @now datetime = ISNULL(CAST(SESSION_CONTEXT(N'TestNow') AS datetime), GETDATE());
    IF ((DATEPART(weekday, @now) + @@DATEFIRST - 2) % 7 + 1) IN (6, 7)
    BEGIN
        INSERT INTO dbo.GoodsAttemptLogs (AttemptDate, LoginName, RowsCount)
        VALUES (@now, SUSER_SNAME(), (SELECT COUNT(*) FROM inserted));
        RAISERROR (N'Не можна додавати товари у суботу та неділю', 16, 1);
    END
    ELSE
        INSERT INTO dbo.Goods (GOOD_ID, NAME, PRICE, QUANTITY, PRODUCER, DEPT_ID, DESCRIPTION)
        SELECT GOOD_ID, NAME, PRICE, QUANTITY, PRODUCER, DEPT_ID, DESCRIPTION
        FROM inserted;
END;
GO

CREATE TRIGGER tr_Sales_AddCheckToDescription
ON dbo.Sales
AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE g
    SET DESCRIPTION = ISNULL(g.DESCRIPTION + N' ', N'') + N'Чек № ' + c.CHECKS
    FROM dbo.Goods g
    INNER JOIN (SELECT GOOD_ID,
                       STRING_AGG(CAST(CHECK_NO AS nvarchar(10)), N', ')
                           WITHIN GROUP (ORDER BY CHECK_NO) AS CHECKS
                FROM inserted
                GROUP BY GOOD_ID) c ON c.GOOD_ID = g.GOOD_ID;
END;
GO

CREATE FUNCTION dbo.fn_cheapest_goods (@SaleDate date, @DeptId decimal(4,0))
RETURNS @Result TABLE (GOOD_NAME nvarchar(50), PRICE float NULL, PRODUCER nvarchar(20) NULL)
AS
BEGIN
    INSERT INTO @Result (GOOD_NAME, PRICE, PRODUCER)
    SELECT DISTINCT g.NAME, g.PRICE, g.PRODUCER
    FROM Goods g
    JOIN Sales s ON s.GOOD_ID = g.GOOD_ID
    WHERE s.DATE_SALE = @SaleDate
      AND g.DEPT_ID = @DeptId
      AND g.PRICE = (SELECT MIN(g2.PRICE)
                     FROM Goods g2
                     JOIN Sales s2 ON s2.GOOD_ID = g2.GOOD_ID
                     WHERE s2.DATE_SALE = @SaleDate AND g2.DEPT_ID = @DeptId);
    IF NOT EXISTS (SELECT 1 FROM @Result)
        INSERT INTO @Result (GOOD_NAME)
        VALUES (N'Товари не були реалізовані у ' + CONVERT(nvarchar(10), @SaleDate, 104));
    RETURN;
END;
GO

CREATE PROCEDURE dbo.usp_delete_sales_by_producer @Producer varchar(20)
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM Goods WHERE PRODUCER = @Producer)
    BEGIN
        PRINT N'Виробника «' + @Producer + N'» не знайдено';
        RETURN;
    END;
    IF NOT EXISTS (SELECT 1 FROM Sales s JOIN Goods g ON g.GOOD_ID = s.GOOD_ID
                   WHERE g.PRODUCER = @Producer)
    BEGIN
        PRINT N'Продажі товарів виробника «' + @Producer + N'» відсутні';
        RETURN;
    END;
    BEGIN TRANSACTION;
    UPDATE Goods
    SET DESCRIPTION = ISNULL(DESCRIPTION + N' ', N'') + N'Інформацію про продажі видалено'
    WHERE PRODUCER = @Producer
      AND GOOD_ID IN (SELECT GOOD_ID FROM Sales);
    DELETE s
    FROM Sales s
    JOIN Goods g ON g.GOOD_ID = s.GOOD_ID
    WHERE g.PRODUCER = @Producer;
    PRINT N'Видалено записів про продажі: ' + CAST(@@ROWCOUNT AS nvarchar(10));
    COMMIT TRANSACTION;
END;
GO

CREATE PROCEDURE dbo.usp_insert_depd
    @new_name varchar(20),
    @new_info varchar(40)
AS
BEGIN
    DECLARE @new_id decimal(4,0);
    SELECT @new_id = ISNULL(MAX(DEPT_ID), 0) + 1 FROM Departments;
    INSERT INTO Departments (DEPT_ID, NAME, INFO) VALUES (@new_id, @new_name, @new_info);
END;
GO

CREATE PROCEDURE dbo.usr_ins_sale
    @GoodId int,
    @Check_no int,
    @Quantity int
AS
BEGIN
    DECLARE @MyOutput int;
    SET @MyOutput = (SELECT COUNT(*) FROM Sales
                     WHERE GOOD_ID = @GoodId AND CHECK_NO = @Check_no);
    IF (@MyOutput > 0)
    BEGIN
        UPDATE Sales SET QUANTITY = QUANTITY + @Quantity
        WHERE GOOD_ID = @GoodId AND CHECK_NO = @Check_no;
        PRINT N'Чек № ' + LTRIM(CAST(@Check_no AS varchar(10)))
            + N': кількість товару № ' + LTRIM(CAST(@GoodId AS varchar(10))) + N' збільшено';
    END
    ELSE
    BEGIN
        IF NOT EXISTS (SELECT 1 FROM Goods WHERE GOOD_ID = @GoodId)
        BEGIN
            PRINT N'Товару з номером ' + LTRIM(CAST(@GoodId AS varchar(10))) + N' не існує';
            RETURN;
        END;
        INSERT INTO Sales (SALE_ID, CHECK_NO, GOOD_ID, DATE_SALE, QUANTITY)
        VALUES ((SELECT ISNULL(MAX(SALE_ID), 0) + 1 FROM Sales),
                @Check_no, @GoodId, GETDATE(), @Quantity);
        PRINT N'Додано продаж: чек № ' + LTRIM(CAST(@Check_no AS varchar(10)))
            + N', товар № ' + LTRIM(CAST(@GoodId AS varchar(10)));
    END;
END;
GO

CREATE FUNCTION dbo.LESS_THAN_AVG ()
RETURNS int
AS
BEGIN
    DECLARE @ROW_COUNT int;
    SET @ROW_COUNT = (SELECT COUNT(*) FROM Goods
                      WHERE PRICE < (SELECT AVG(PRICE) FROM Goods));
    RETURN @ROW_COUNT;
END;
GO

CREATE FUNCTION dbo.count_goods (@new_price money)
RETURNS int
AS
BEGIN
    DECLARE @temp_count int;
    SET @temp_count = (SELECT COUNT(*) FROM Goods WHERE PRICE < @new_price);
    RETURN @temp_count;
END;
GO

CREATE FUNCTION dbo.fn_workers_ith (@i int, @k float)
RETURNS @result TABLE
(
    [id] int,
    [worker] nvarchar(20),
    [dept] nvarchar(20),
    [info] nvarchar(20),
    [dept_sales] decimal(12, 2)
)
AS
BEGIN
    DECLARE @w_id int, @w_name nvarchar(20), @d_name nvarchar(20),
            @w_info nvarchar(20), @d_sum decimal(12, 2);
    IF @i < 1
        RETURN;
    DECLARE workers_cursor CURSOR SCROLL STATIC READ_ONLY LOCAL FOR
        SELECT w.WORKERS_ID, w.NAME, d.NAME, w.INFORMATION, ds.TOTAL
        FROM Workers w
        INNER JOIN Departments d ON d.DEPT_ID = w.DEPT_ID
        INNER JOIN (SELECT g.DEPT_ID, SUM(s.QUANTITY * g.PRICE) AS TOTAL
                    FROM Sales s
                    INNER JOIN Goods g ON g.GOOD_ID = s.GOOD_ID
                    GROUP BY g.DEPT_ID
                    HAVING SUM(s.QUANTITY * g.PRICE) < @k) ds
                ON ds.DEPT_ID = w.DEPT_ID
        ORDER BY w.WORKERS_ID;
    OPEN workers_cursor;
    FETCH ABSOLUTE @i FROM workers_cursor
        INTO @w_id, @w_name, @d_name, @w_info, @d_sum;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        INSERT INTO @result VALUES (@w_id, @w_name, @d_name, @w_info, @d_sum);
        FETCH RELATIVE @i FROM workers_cursor
            INTO @w_id, @w_name, @d_name, @w_info, @d_sum;
    END;
    CLOSE workers_cursor;
    DEALLOCATE workers_cursor;
    RETURN;
END;
GO

CREATE PROCEDURE dbo.usp_add_good
    @name varchar(20),
    @price float,
    @quantity int,
    @producer varchar(20),
    @dept_id decimal(4, 0),
    @description nvarchar(500) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    IF @name IS NULL OR LTRIM(RTRIM(@name)) = ''
        THROW 51003, N'Назва товару не може бути порожньою', 1;
    IF @price IS NULL OR @price <= 0
        THROW 51001, N'Ціна товару має бути додатною', 1;
    IF @quantity IS NULL OR @quantity < 0
        THROW 51004, N'Кількість товару не може бути від’ємною', 1;
    IF NOT EXISTS (SELECT 1 FROM Departments WHERE DEPT_ID = @dept_id)
        THROW 51002, N'Відділу з указаним номером не існує', 1;
    DECLARE @id int = (SELECT ISNULL(MAX(GOOD_ID), 0) + 1 FROM Goods);
    INSERT INTO Goods (GOOD_ID, NAME, PRICE, QUANTITY, PRODUCER, DEPT_ID, DESCRIPTION)
    VALUES (@id, @name, @price, @quantity, @producer, @dept_id, @description);
    SELECT @id AS GOOD_ID;
END;
GO
