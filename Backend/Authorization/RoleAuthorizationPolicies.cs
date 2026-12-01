using Microsoft.AspNetCore.Authorization;

namespace Backend.Authorization;

public static class RoleAuthorizationPolicies
{
    public const string AdminOnly = "AdminOnly";
    public const string ManageEmployees = "ManageEmployees";
    public const string ManageAccounts = "ManageAccounts";
    public const string ViewProducts = "ViewProducts";
    public const string ManageProducts = "ManageProducts";
    public const string ManagePurchasing = "ManagePurchasing";
    public const string ConfirmReceiving = "ConfirmReceiving";
    public const string ManageInventoryDraft = "ManageInventoryDraft";
    public const string ApproveInventoryAdjustment = "ApproveInventoryAdjustment";
    public const string AccessPos = "AccessPOS";
    public const string ApproveReturn = "ApproveReturn";
    public const string ExecuteRefund = "ExecuteRefund";
    public const string ManagePromotions = "ManagePromotions";
    public const string ViewFinancialReports = "ViewFinancialReports";
    public const string ViewInventoryReports = "ViewInventoryReports";

    public const string AdminRole = "ADMIN";
    public const string ManagerRole = "MANAGER";
    public const string CashierRole = "CASHIER";
    public const string WarehouseStaffRole = "WAREHOUSE_STAFF";

    public static void Configure(AuthorizationOptions options)
    {
        // Account management is the only area for ADMIN (Task 8.5.13, decision D3).
        AddPolicy(options, AdminOnly, AdminRole);
        AddPolicy(options, ManageAccounts, AdminRole);

        // Employee profiles are managed by MANAGER only (decision D1/D2).
        AddPolicy(options, ManageEmployees, ManagerRole);

        // Business policies: ADMIN removed; the other roles keep exactly their previous rights.
        AddPolicy(
            options,
            ViewProducts,
            ManagerRole,
            CashierRole,
            WarehouseStaffRole);
        AddPolicy(options, ManageProducts, ManagerRole);
        AddPolicy(options, ManagePurchasing, ManagerRole, WarehouseStaffRole);
        AddPolicy(options, ConfirmReceiving, ManagerRole);
        AddPolicy(options, ManageInventoryDraft, ManagerRole, WarehouseStaffRole);
        AddPolicy(options, ApproveInventoryAdjustment, ManagerRole);
        AddPolicy(options, AccessPos, ManagerRole, CashierRole);
        AddPolicy(options, ApproveReturn, ManagerRole);
        AddPolicy(options, ExecuteRefund, ManagerRole);
        AddPolicy(options, ManagePromotions, ManagerRole);
        AddPolicy(options, ViewFinancialReports, ManagerRole);
        AddPolicy(options, ViewInventoryReports, ManagerRole, WarehouseStaffRole);
    }

    private static void AddPolicy(
        AuthorizationOptions options,
        string policyName,
        params string[] allowedRoleCodes)
    {
        options.AddPolicy(policyName, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.AddRequirements(new RoleRequirement(allowedRoleCodes));
        });
    }
}
