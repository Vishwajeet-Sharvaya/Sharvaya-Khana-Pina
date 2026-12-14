USE [SharvayaPetPooja]
GO
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

-- ==================================================
-- Insert / Update : Employee
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[Employee_INS_UPD]
    @pkID BIGINT,
    @OutletId INT,
    @Name NVARCHAR(150),
    @Phone NVARCHAR(30) = NULL,
    @Email NVARCHAR(150) = NULL,
    @RoleId INT,
    @Salary DECIMAL(18, 2) = 0,
    @JoinDate DATE = NULL,
    @IsActive BIT = 1,
    @LoginUserID NVARCHAR(50) = NULL,
    @ReturnCode INT OUTPUT,
    @ReturnMsg NVARCHAR(255) OUTPUT
AS
BEGIN
    BEGIN TRANSACTION ChkPoint
    BEGIN TRY
        SET @ReturnCode = 0;
        SET @ReturnMsg = '';

        IF NOT EXISTS (SELECT 1 FROM dbo.MST_Employee WHERE EmpId = @pkID AND OutletId = @OutletId)
        BEGIN
            INSERT INTO dbo.MST_Employee (OutletId, Name, Phone, Email, RoleId, Salary, JoinDate, IsActive)
            VALUES (@OutletId, @Name, @Phone, @Email, @RoleId, @Salary, ISNULL(@JoinDate, CAST(GETDATE() AS DATE)), @IsActive);

            SET @ReturnCode = 1;
            SET @ReturnMsg = 'Employee Added Successfully !';
        END
        ELSE
        BEGIN
            UPDATE dbo.MST_Employee
            SET Name = @Name,
                Phone = @Phone,
                Email = @Email,
                RoleId = @RoleId,
                Salary = @Salary,
                JoinDate = ISNULL(@JoinDate, JoinDate),
                IsActive = @IsActive
            WHERE EmpId = @pkID AND OutletId = @OutletId;

            SET @ReturnCode = 2;
            SET @ReturnMsg = 'Employee Updated Successfully !';
        END

        COMMIT TRANSACTION ChkPoint
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION ChkPoint;
        DECLARE @ErrorMessage NVARCHAR(4000) = ERROR_MESSAGE();
        DECLARE @ErrorSeverity INT = ERROR_SEVERITY();
        DECLARE @ErrorState INT = ERROR_STATE();
        RAISERROR (@ErrorMessage, @ErrorSeverity, @ErrorState);

        SET @ReturnCode = 0;
        SET @ReturnMsg = 'Some Error occurred';
    END CATCH

    SELECT @ReturnCode AS ReturnCode, @ReturnMsg AS ReturnMsg;
END
GO

-- ==================================================
-- List / Search / Paginate : Employee
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[EmployeeList]
    @pkID BIGINT = 0,
    @OutletId INT = 1,
    @LoginUserID NVARCHAR(50) = NULL,
    @SearchKey NVARCHAR(100) = NULL,
    @PageNo INT = 1,
    @PageSize INT = 50,
    @TotalCount INT = 0 OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    IF @PageNo <= 0 SET @PageNo = 1;
    IF @PageSize <= 0 SET @PageSize = 50;

    DECLARE @StartNo INT = (@PageNo * @PageSize) - (@PageSize - 1);

    SELECT @TotalCount = COUNT(1)
    FROM dbo.MST_Employee
    WHERE OutletId = @OutletId;

    IF (@SearchKey IS NOT NULL AND LTRIM(RTRIM(@SearchKey)) <> '')
    BEGIN
        SELECT e.EmpId AS pkID, e.OutletId, e.Name, e.Phone, e.Email, e.RoleId, r.RoleName, e.Salary, e.JoinDate, e.IsActive
        FROM dbo.MST_Employee e
        LEFT JOIN dbo.MST_Role r ON e.RoleId = r.RoleId
        WHERE e.OutletId = @OutletId
          AND CONCAT(ISNULL(e.Name, ''), ' ', ISNULL(e.Phone, ''), ' ', ISNULL(r.RoleName, '')) LIKE CONCAT('%', @SearchKey, '%')
        ORDER BY e.JoinDate DESC;
        RETURN;
    END

    IF (@pkID = 0 OR @pkID IS NULL)
    BEGIN
        SELECT e.EmpId AS pkID, e.OutletId, e.Name, e.Phone, e.Email, e.RoleId, r.RoleName, e.Salary, e.JoinDate, e.IsActive
        FROM dbo.MST_Employee e
        LEFT JOIN dbo.MST_Role r ON e.RoleId = r.RoleId
        WHERE e.OutletId = @OutletId
        ORDER BY e.EmpId DESC
        OFFSET @StartNo - 1 ROWS
        FETCH NEXT @PageSize ROWS ONLY;
    END
    ELSE
    BEGIN
        SELECT e.EmpId AS pkID, e.OutletId, e.Name, e.Phone, e.Email, e.RoleId, r.RoleName, e.Salary, e.JoinDate, e.IsActive
        FROM dbo.MST_Employee e
        LEFT JOIN dbo.MST_Role r ON e.RoleId = r.RoleId
        WHERE e.EmpId = @pkID AND e.OutletId = @OutletId;
    END
END
GO

-- ==================================================
-- Delete : Employee
-- ==================================================
CREATE OR ALTER PROCEDURE [dbo].[Employee_DEL]
    @pkID BIGINT,
    @OutletId INT = 1,
    @ReturnCode INT OUTPUT,
    @ReturnMsg NVARCHAR(255) OUTPUT
AS
BEGIN
    BEGIN TRANSACTION ChkPoint
    BEGIN TRY
        DELETE FROM dbo.MST_Employee WHERE EmpId = @pkID AND OutletId = @OutletId;
        SET @ReturnCode = 1;
        SET @ReturnMsg = 'Employee Deleted Successfully';
        COMMIT TRANSACTION ChkPoint
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION ChkPoint;
        DECLARE @ErrorMessage NVARCHAR(4000) = ERROR_MESSAGE();
        DECLARE @ErrorSeverity INT = ERROR_SEVERITY();
        DECLARE @ErrorState INT = ERROR_STATE();
        RAISERROR (@ErrorMessage, @ErrorSeverity, @ErrorState);

        SET @ReturnCode = 0;
        SET @ReturnMsg = 'Some Error occurred';
    END CATCH

    SELECT @ReturnCode AS ReturnCode, @ReturnMsg AS ReturnMsg;
END
GO
