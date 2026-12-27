import {useContext, useEffect, useState} from "react";
import {useInfiniteQuery, type InfiniteData} from "@tanstack/react-query";
import {ModalContext} from "../context/ModalContext";
import {DataProvider} from "./DataProvider";
import type {BaseEntityId} from "../types/Entities";
import type {SelectOption} from "../types/Filters";
import type {GridData} from "../types/Response";

// Ключи react-query для инвалидации после мутаций
export const gridKey = (apiPath: string) => ['grid', apiPath] as const;
export const itemKey = (apiPath: string) => ['item', apiPath] as const;
export const selectKey = (apiPath: string) => ['select', apiPath] as const;

const toOption = <T extends BaseEntityId>(e: T): SelectOption => ({
    value: e.id.toString(),
    title: (e as { name?: string, number?: string }).name
        ?? (e as { name?: string, number?: string }).number ?? '',
});

// Дебаунс поискового ввода: запрос уходит только после паузы в печати
export const useDebouncedValue = (value: string, delayMs: number = 300): string => {
    const [debounced, setDebounced] = useState(value);
    useEffect(() => {
        const timer = setTimeout(() => setDebounced(value), delayMs);
        return () => clearTimeout(timer);
    }, [value, delayMs]);
    return debounced;
}

// Виртуализированный селект справочника: страницы догружаются по мере прокрутки (fetchNextPage),
// поиск — серверный (поле search в GridOptions), ключ включает поисковый запрос.
export const useInfiniteSelectOptions = <T extends BaseEntityId>(
    apiPath: string | undefined,
    search: string,
    ignoreArchive = false,
    enabled = true,
) => {
    const mContext = useContext(ModalContext);
    const debouncedSearch = useDebouncedValue(search);
    const query = useInfiniteQuery<GridData<T> | undefined, Error, InfiniteData<GridData<T> | undefined, number>, Array<unknown>, number>({
        queryKey: [...selectKey(apiPath ?? ''), ignoreArchive, debouncedSearch],
        enabled: enabled && apiPath !== undefined && apiPath !== '',
        initialPageParam: 1,
        getNextPageParam: (lastPage) =>
            lastPage && lastPage.page.page < lastPage.page.totalPages ? lastPage.page.page + 1 : undefined,
        queryFn: async ({pageParam}) => {
            const dp = new DataProvider<T>(apiPath!, mContext, ignoreArchive);
            return await dp.getPage(pageParam, debouncedSearch);
        },
    });

    const options: Array<SelectOption> = (query.data?.pages ?? [])
        .flatMap(p => (p?.items ?? []).map(toOption));
    const totalCount = query.data?.pages[0]?.page.totalCount ?? options.length;

    return {...query, options, totalCount, debouncedSearch};
}
