import type { components } from "./schema";

type Schemas = components["schemas"];

export type AuthResponse = Schemas["AuthResponse"];
export type SessionInfo = Schemas["SessionInfoDto"];
export type Address = Schemas["AddressDto"];
export type SupplierProfile = Schemas["SupplierProfileDto"];
export type UpdateSupplierProfile = Schemas["UpdateSupplierProfileRequest"];
export type DocumentSummary = Schemas["DocumentSummaryDto"];
export type DocumentDetail = Schemas["DocumentDetailDto"];
export type ReviewQueueItem = Schemas["DocumentSummaryWithSupplierDto"];
export type ExtractedField = Schemas["ExtractedFieldDto"];
export type ValidationFinding = Schemas["ValidationFinding"];
export type Evaluation = Schemas["EvaluationDto"];
export type RuleOutcome = Schemas["RuleOutcome"];
export type Project = Schemas["ProjectDto"];
export type PurchaseOrder = Schemas["PurchaseOrderDto"];
export type ImportResult = Schemas["ImportResultDto"];
export type ReprominImportResult = Schemas["ReprominImportResultDto"];
export type UpdateRepromin = Schemas["UpdateReprominRequest"];
export type ExchangeRate = Schemas["ExchangeRateDto"];
export type UpsertExchangeRate = Schemas["UpsertExchangeRateRequest"];
export type AuditEntry = Schemas["AuditEntryDto"];
export type MiningCompany = Schemas["MiningCompanyDto"];
export type CreateMiningCompany = Schemas["CreateMiningCompanyRequest"];
export type CreateProject = Schemas["CreateProjectRequest"];
export type Dashboard = Schemas["DashboardDto"];
export type Indicator = Schemas["IndicatorDto"];
export type MonthlyPoint = Schemas["MonthlyPointDto"];
export type SupplierImpact = Schemas["SupplierImpactDto"];
export type Breakdown = Schemas["BreakdownDto"];
export type SupplierListItem = Schemas["SupplierListItemDto"];
export type SupplierDetail = Schemas["SupplierDetailDto"];
export type PayrollSnapshot = Schemas["PayrollSnapshotDto"];
export type ExpiryAlert = Schemas["ExpiryAlertDto"];
export type RuleSetSummary = Schemas["RuleSetSummaryDto"];
export type RuleSetDefinition = Schemas["RuleSetDefinition"];

// .NET adds `null` to an enum schema when any property uses it as nullable; the enum itself never is.
export type DocumentType = NonNullable<Schemas["DocumentType"]>;
export type DocumentStatus = NonNullable<Schemas["DocumentStatus"]>;
export type Regime = NonNullable<Schemas["Regime"]>;
export type Severity = NonNullable<Schemas["Severity"]>;
export type SiteType = NonNullable<Schemas["SiteType"]>;
export type IibbJurisdiction = NonNullable<Schemas["IibbJurisdiction"]>;
export type SupplierCategory = NonNullable<Schemas["SupplierCategory"]>;
export type OrderType = NonNullable<Schemas["OrderType"]>;
export type ReprominStatus = NonNullable<Schemas["ReprominStatus"]>;
