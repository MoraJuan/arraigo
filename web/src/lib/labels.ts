import type {
  DocumentStatus,
  DocumentType,
  EvidenceState,
  IibbJurisdiction,
  OrderType,
  Regime,
  ReprominStatus,
  SignalKind,
  SignalLevel,
  SiteType,
  SupplierCategory,
} from "@/lib/api/types";

export const DOCUMENT_TYPES: DocumentType[] = [
  "ArcaCertificate",
  "F931",
  "PayrollDeclaration",
  "ArtCertificate",
  "IibbCertificate",
  "SiteLicense",
];

export const documentTypeLabel: Record<DocumentType, string> = {
  ArcaCertificate: "Constancia de inscripción ARCA",
  F931: "Formulario F.931",
  PayrollDeclaration: "DDJJ de nómina",
  ArtCertificate: "Certificado de ART",
  IibbCertificate: "Constancia de Ingresos Brutos",
  SiteLicense: "Habilitación de establecimiento",
};

export const documentTypeHint: Record<DocumentType, string> = {
  ArcaCertificate: "CUIT, razón social y domicilio fiscal",
  F931: "Cargas sociales del último período",
  PayrollDeclaration: "Empleados con su residencia",
  ArtCertificate: "Vigencia y trabajadores cubiertos",
  IibbCertificate: "Régimen y jurisdicción sede",
  SiteLicense: "Taller, depósito u oficina habilitada",
};

export const documentStatusLabel: Record<DocumentStatus, string> = {
  Pending: "En cola",
  Processing: "Analizando…",
  Extracted: "Extraído",
  Validated: "Validado",
  Observed: "Observado",
  NeedsReview: "Revisar",
  Rejected: "Rechazado",
};

export const regimeLabel: Record<Regime, string> = {
  SanJuan2827M: "Local San Juan",
  Rigi: "RIGI",
};

export const regimeSource: Record<Regime, string> = {
  SanJuan2827M: "Ley 2827-M · Decreto 10/2026",
  Rigi: "Ley 27.742 · Decreto 1366/2026",
};

export const siteTypeLabel: Record<SiteType, string> = {
  None: "Sin establecimiento",
  Workshop: "Taller",
  Warehouse: "Depósito",
  Office: "Oficina",
};

export const iibbLabel: Record<IibbJurisdiction, string> = {
  SanJuanLocal: "Contribuyente local de San Juan",
  MultilateralAgreement: "Convenio Multilateral",
  OtherProvince: "Otra provincia",
};

export const categoryLabel: Record<SupplierCategory, string> = {
  Industrial: "Industrial",
  Commercial: "Comercial",
  Services: "Servicios",
};

export const orderTypeLabel: Record<OrderType, string> = {
  Goods: "Bien",
  Works: "Obra",
  Services: "Servicio",
};

export const reprominLabel: Record<ReprominStatus, string> = {
  Unknown: "Sin datos",
  Registered: "Inscripto",
  NotRegistered: "No inscripto",
  Expired: "Vencido",
};

export const severityLabel = { Error: "Error", Warning: "Advertencia" } as const;

/** Where the data behind a rule comes from, and its state. */
export const evidenceLabel: Record<EvidenceState, string> = {
  Valid: "Documento vigente",
  Missing: "Falta documento",
  Expired: "Documento vencido",
  InProcess: "En lectura o revisión",
  Invalid: "Documento con errores",
  Declared: "Declarado por la empresa",
  Registry: "Registro provincial",
};

export const signalLevelLabel: Record<SignalLevel, string> = {
  High: "Prioridad alta",
  Medium: "Prioridad media",
  Low: "Prioridad baja",
};

export const signalKindLabel: Record<SignalKind, string> = {
  SharedEmployees: "Personal compartido",
  SharedSite: "Domicilio compartido",
  ResidentJump: "Salto de residentes",
};

/** Attribute keys returned in EvaluationDto.attributes. */
export const attributeLabel: Record<string, string> = {
  departamentoOperativo: "Departamento operativo",
  categoria: "Categoría",
  empleados: "Empleados",
  proveedorComunidad: "Proveedor de comunidad",
};

export function attributeValue(key: string, value: string): string {
  if (key === "categoria" && value in categoryLabel)
    return categoryLabel[value as SupplierCategory];
  if (value === "True" || value === "true") return "Sí";
  if (value === "False" || value === "false") return "No";
  return value;
}

/** Human labels for extracted field names (camelCase keys from the extractor). */
const fieldLabels: Record<string, string> = {
  cuit: "CUIT",
  employerCuit: "CUIT del empleador",
  insuredCuit: "CUIT asegurado",
  legalName: "Razón social",
  fiscalProvince: "Provincia fiscal",
  fiscalDepartment: "Departamento fiscal",
  fiscalLocality: "Localidad fiscal",
  address: "Domicilio",
  activities: "Actividades",
  issuedOn: "Fecha de emisión",
  period: "Período",
  employees: "Empleados",
  insurer: "Aseguradora",
  validFrom: "Vigencia desde",
  validTo: "Vigencia hasta",
  coveredWorkers: "Trabajadores cubiertos",
  regime: "Régimen",
  seatJurisdiction: "Jurisdicción sede",
  siteType: "Tipo de establecimiento",
  municipality: "Municipio",
  expiresOnDate: "Vencimiento",
  province: "Provincia",
  department: "Departamento",
  locality: "Localidad",
};

export function fieldLabel(name: string): string {
  const key = name.split(".").pop() ?? name;
  if (fieldLabels[key]) return fieldLabels[key];
  const spaced = key.replace(/([a-z0-9])([A-Z])/g, "$1 $2").replace(/[_-]/g, " ");
  return spaced.charAt(0).toUpperCase() + spaced.slice(1).toLowerCase();
}

/**
 * Computed properties of the domain record that the API serializes into extractedJson.
 * They are not extracted data, so the UI hides them.
 */
export const DERIVED_FIELDS = new Set(["subjectCuit", "criticalFields", "paysInSanJuan"]);

/** Translates enum values inside extracted fields (siteType, IIBB regime). */
export function fieldValueLabel(name: string, value: string): string {
  if (name === "siteType" && value in siteTypeLabel) return siteTypeLabel[value as SiteType];
  if (name === "regime" && value in iibbLabel) return iibbLabel[value as IibbJurisdiction];
  return value;
}
