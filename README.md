# Sharvya Khana Pina — Restaurant POS & ERP

An enterprise **ASP.NET Core MVC + REST API (.NET 10)** Restaurant POS, Kitchen Display (KDS), Inventory, Procurement, QR Digital Menu, and Multilingual AI Copilot platform.

## Architecture Overview

```text
SharvyaKhanaPina/
├── Common/                     # Shared ServiceResponse<T> wrapper
├── Controllers/                # MVC Controllers
│   └── Api/                    # Versioned REST API (JWT + Swagger)
├── Database/
│   └── StoredProcedures/       # Standard SQL SPs (*_INS_UPD, *List, *_DEL)
├── Extensions/                 # Clean DI registration (ServiceCollectionExtensions)
├── Helpers/                    # DatabaseHelper, OutletContextHelper, TenantContext, FinYearHelper, PasswordHelper
├── Models/                     # Domain entities, DTOs, ViewModels, AI models
├── Services/
│   ├── Interfaces/             # Service contracts (16 modules)
│   └── Implementations/        # Business logic & parameterized SQL queries
├── Views/                      # Razor views & shared partials (_AIChatbot, _Layout)
└── wwwroot/                    # Static assets, CSS design system & i18n.js
```

## Stored Procedure Convention (`Database/StoredProcedures/`)

All standardized stored procedures follow the company ERP naming and transactional pattern:
- **`<Entity>_INS_UPD`** — Upsert with `BEGIN TRANSACTION ChkPoint`, `TRY/CATCH`, `@ReturnCode INT OUTPUT` (`1` = Added, `2` = Updated, `0` = Error), and `@ReturnMsg NVARCHAR(255) OUTPUT`
- **`<Entity>List`** — Search (`@SearchKey`), single-record lookup (`@pkID`), and `OFFSET/FETCH` pagination (`@PageNo`, `@PageSize`, `@TotalCount OUTPUT`), scoped by `CompanyId`, `OutletId`, and `FinYear`
- **`<Entity>_DEL`** — Transactional delete/cancel with `ChkPoint` rollback safety and `@ReturnCode` / `@ReturnMsg` outputs

## Multi-Tenant Scoping (Company • Location/Outlet • Financial Year)

Transactional records (`Orders`, `PurchaseOrders`, `StockTransactions`, `QR_TableToken`, etc.) and document numbering (`ORD-MMM-NNN`, `PB-MMM-NNN`) are partitioned by:
- **`CompanyId`** — Organization / Company scope
- **`OutletId`** — Branch / Location scope (with SuperAdmin branch switching via `OutletContextHelper`)
- **`FinYear`** — April–March Indian Financial Year (`FinYearHelper`, e.g., `2026-2027`)

Resolved uniformly through `OutletContextHelper.GetTenantContext(HttpContext)` → `TenantContext(CompanyId, OutletId, FinYear)`.

## Key Modules
- **POS Billing & Running KOTs** (`/Billing`, `/Billing/Kot`, `/Billing/Orders`)
- **Kitchen Display System (KDS)** (`/Kitchen`)
- **Floor & Table Management + Reservations** (`/Table`, `/Reservation`)
- **QR Code Table Menu & Live Order Approval** (`/QrManagement`, `/QrMenu`)
- **Inventory, Recipes & Stock Posting** (`/Inventory`, `/Inventory/StockPosting`)
- **Vendor Purchases & Stock History** (`/Purchase`)
- **Menu Management & BCG Profitability Matrix** (`/Menu`, `/AI`)
- **Multilingual AI Copilot** (`English • हिन्दी • ગુજરાતી • Français`) — Floating widget + `/AI` tab
- **Multi-Outlet Branch, Role & Notification Settings** (`/Admin`, `/Admin/Branches`)
- **REST API & Swagger UI** (`/swagger`)

## Running Locally

1. Configure your SQL Server connection string in `appsettings.json` (`ConnectionStrings:DefaultConnection`).
2. Open `SharvyaKhanaPina.csproj` in Visual Studio or run:
   ```powershell
   dotnet run
   ```
3. Browse to `http://localhost:5250` (or `https://localhost:7042`) and `/swagger` for API documentation.
