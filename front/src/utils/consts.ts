import type {PageView} from "../types/PageView";

export const BASE_PAGE_ROUTE: string = '/'


export const UNIT_PAGE_ROUTE: string = '/unit'
export const UNIT_API_PATH: string = '/Unit'

export const RESOURCE_PAGE_ROUTE: string = '/resource'
export const RESOURCE_API_PATH: string = '/Resource'

export const CLIENT_PAGE_ROUTE: string = '/client'
export const CLIENT_API_PATH: string = '/Client'


export const BALANCE_PAGE_ROUTE: string = '/balance'
export const BALANCE_API_PATH: string = '/Balance'

export const INCOME_PAGE_ROUTE: string = '/income'
export const INCOME_API_PATH: string = '/Income'

export const SHIPMENT_PAGE_ROUTE: string = '/shipment'
export const SHIPMENT_API_PATH: string = '/Shipment'

// Прокси picker'ов CRM/billing на бэке warehouse (JWT-пользователь)
export const CRM_CLIENTS_API_PATH: string = '/api/integrations/crm-clients'
export const BILLING_INVOICES_API_PATH: string = '/api/integrations/billing-invoices'

export const WAREHOUSE_API_PATH: string = '/Warehouse'
export const WAREHOUSE_KEY: string = 'warehouseId'
export const WAREHOUSE_HEADER: string = 'X-Warehouse-Id'

export const LOGIN_PAGE_ROUTE: string = '/login'
export const AUTH_API_PATH: string = '/Auth'
export const TOKEN_KEY: string = 'token'


// Максимум pageSize на бэке (GridOptionsDto: [Range(1, 200)]) — больше нельзя запрашивать за раз
export const MAX_PAGE_SIZE = 200
// Порция справочника, догружаемая в виртуализированный селект при прокрутке/поиске
export const SELECT_PAGE_SIZE = 50

export const DEFAULT_PAGE_VIEW: PageView = {page: 1, size: 10, totalPages: 0}
export const DATE_FORMAT: string = 'yyyy-MM-dd'