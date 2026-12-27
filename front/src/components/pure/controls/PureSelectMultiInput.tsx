import {useEffect, useRef, useState} from "react";
import {ChevronDown, Search} from "lucide-react";
import type {SelectOption} from "../../../types/Filters";
import type {BaseEntityId} from "../../../types/Entities";
import {useInfiniteSelectOptions} from "../../../api/queries";
import VirtualOptionsList from "./VirtualOptionsList";
import {useTranslation} from "../../../i18n/locale";

type SelectMultiInputOptions = {
    options?: Array<SelectOption>,
    apiPath?: string,
    ignoreArchive?: boolean,
    selectedOptions: Array<SelectOption>,
    onChange: (values: Array<SelectOption>) => void,
}

const PureSelectMultiInput = ({options = [], apiPath, ignoreArchive = false, selectedOptions = [], onChange}: SelectMultiInputOptions) => {

    const {t} = useTranslation();
    const [open, setOpen] = useState(false);
    const [search, setSearch] = useState('');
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

    const visibleOptions = isAsync ? asyncOptions.options
        : options.filter(o => o.title.toLowerCase().includes(search.trim().toLowerCase()));
    const totalCount = isAsync ? asyncOptions.totalCount : visibleOptions.length;

    useEffect(() => {
        if (open) searchRef.current?.focus();
    }, [open]);

    useEffect(() => {
        if (!open) return;
        const onDocClick = (e: MouseEvent) => {
            if (rootRef.current && !rootRef.current.contains(e.target as Node)) setOpen(false);
        };
        document.addEventListener('mousedown', onDocClick);
        return () => document.removeEventListener('mousedown', onDocClick);
    }, [open]);

    const isSelected = (option: SelectOption) =>
        selectedOptions.some(selected => selected.value === option.value);

    const handleToggleOption = (option: SelectOption) => {
        if (isSelected(option)) {
            onChange(selectedOptions.filter(selected => selected.value !== option.value));
        } else {
            onChange([...selectedOptions, option]);
        }
    };

    return (
        <div ref={rootRef} className='vselect'>
            <button type='button'
                    className='btn btn-outline-dark w-100 vselect__toggle'
                    onClick={toggleOpen}>
                <span className='d-flex gap-1 flex-wrap me-auto'>
                    {selectedOptions.length > 0 ?
                        selectedOptions.map(e =>
                            <span key={e.value} className='SelectedItem ps-1 pe-1 rounded-1'>{e.title}</span>
                        ) :
                        <span>{t('filter.selectPlaceholder')}</span>
                    }
                </span>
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
                        isSelected={isSelected}
                        onSelect={handleToggleOption}
                        onNeedMore={isAsync ? () => { void asyncOptions.fetchNextPage(); } : undefined}
                    />
                </div>
            )}
        </div>
    );
}

export default PureSelectMultiInput
