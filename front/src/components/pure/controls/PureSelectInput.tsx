import {useEffect, useRef, useState} from "react";
import {ChevronDown, Search} from "lucide-react";
import type {SelectOption} from "../../../types/Filters";
import type {BaseEntityId} from "../../../types/Entities";
import {useInfiniteSelectOptions} from "../../../api/queries";
import VirtualOptionsList from "./VirtualOptionsList";
import {useTranslation} from "../../../i18n/locale";

type SelectInputOptions = {
    // Статичные опции (клиентский поиск по уже загруженному списку)
    options?: Array<SelectOption>,
    // Либо справочник с бэка: серверный поиск + постраничная догрузка при прокрутке
    apiPath?: string,
    ignoreArchive?: boolean,
    onChange: (value: string) => void,
    selected?: SelectOption | undefined,
    size?: 'large' | 'medium'
}

const PureSelectInput = ({options = [], apiPath, ignoreArchive = false, onChange, selected}: SelectInputOptions) => {
    const {t} = useTranslation();
    const [open, setOpen] = useState(false);
    const [search, setSearch] = useState('');
    // Меню — fixed по координатам контрола: absolute резалось бы overflow:hidden у таблицы
    // позиций и скролл-контейнером контента
    const [menuPos, setMenuPos] = useState<{top: number, left: number, width: number} | undefined>(undefined);
    const rootRef = useRef<HTMLDivElement>(null);
    const searchRef = useRef<HTMLInputElement>(null);

    const toggleOpen = () => {
        if (!open && rootRef.current) {
            const rect = rootRef.current.getBoundingClientRect();
            setMenuPos({top: rect.bottom + 4, left: rect.left, width: rect.width});
        }
        setOpen(o => !o);
    };

    const isAsync = apiPath !== undefined;
    const asyncOptions = useInfiniteSelectOptions<BaseEntityId>(apiPath, search, ignoreArchive, open);

    // Статичный режим: фильтруем по подстроке на клиенте
    const visibleOptions = isAsync ? asyncOptions.options
        : options.filter(o => o.title.toLowerCase().includes(search.trim().toLowerCase()));

    const totalCount = isAsync ? asyncOptions.totalCount : visibleOptions.length;

    useEffect(() => {
        if (open) searchRef.current?.focus();
    }, [open]);

    // Закрытие по клику вне контрола
    useEffect(() => {
        if (!open) return;
        const onDocClick = (e: MouseEvent) => {
            if (rootRef.current && !rootRef.current.contains(e.target as Node)) setOpen(false);
        };
        document.addEventListener('mousedown', onDocClick);
        return () => document.removeEventListener('mousedown', onDocClick);
    }, [open]);

    const pick = (option: SelectOption) => {
        onChange(option.value);
        setOpen(false);
        setSearch('');
    };

    const displayTitle = selected?.title
        || visibleOptions.find(o => o.value === selected?.value)?.title
        || t('filter.notSelected');

    return (
        <div ref={rootRef} className='vselect'>
            <button type='button'
                    className='form-select vselect__toggle'
                    onClick={toggleOpen}>
                <span className='vselect__toggle-title'>{displayTitle}</span>
                <ChevronDown size={16} className='vselect__toggle-icon'/>
            </button>
            {open && (
                <div className='vselect__menu' style={menuPos}>
                    <div className='vselect__search'>
                        <Search size={14}/>
                        <input ref={searchRef}
                               value={search}
                               placeholder={t('filter.searchPlaceholder')}
                               onChange={(e) => setSearch(e.target.value)}
                               onKeyDown={(e) => { if (e.key === 'Escape') setOpen(false); }}/>
                    </div>
                    <VirtualOptionsList
                        options={visibleOptions}
                        totalCount={totalCount}
                        hasMore={isAsync ? asyncOptions.hasNextPage : false}
                        loading={isAsync ? asyncOptions.isFetching : false}
                        isSelected={(o) => o.value === selected?.value}
                        onSelect={pick}
                        onNeedMore={isAsync ? () => { void asyncOptions.fetchNextPage(); } : undefined}
                    />
                </div>
            )}
        </div>
    );
}

export default PureSelectInput
