import {createGridApi} from "./Api";
import type {FilterDto, GridOptions} from "../types/Request";
import type {ModalContextType} from "../types/Modal";
import type {GridData} from "../types/Response";
import {SELECT_PAGE_SIZE} from "../utils/consts";

// Доступ к данным справочника для виртуализированных селектов: одна страница за запрос
// (поиск и пагинация — на бэке, весь справочник в браузер не тянем).
export class DataProvider<T> {

    private readonly loadData: (options: GridOptions) => Promise<GridData<T> | undefined>;

    private readonly ignoreArchive: boolean;

    constructor(entityPath: string, mContext: ModalContextType, ignoreArchive = false) {
        this.loadData = createGridApi<T>(entityPath, mContext).load;
        this.ignoreArchive = ignoreArchive;
    }

    public getPage(page: number, search?: string): Promise<GridData<T> | undefined>
    {
        const filters: Array<FilterDto> = this.ignoreArchive ? [] : [{propertyName:'IsArchive', type:'equal', argument:'false'}];
        const trimmed = search?.trim();
        return this.loadData({
            page,
            pageSize: SELECT_PAGE_SIZE,
            search: trimmed ? trimmed : undefined,
            filters,
        });
    }
}
