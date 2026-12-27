import {useEffect, useRef, useState} from "react";
import type {SelectOption} from "../../../types/Filters";
import {useTranslation} from "../../../i18n/locale";

export const ROW_HEIGHT = 36;
const VIEWPORT_HEIGHT = 252;
const OVERSCAN = 5;

type VirtualOptionsListProps = {
    options: Array<SelectOption>,
    // Всего элементов на сервере; может быть больше подгруженных — скроллбар честный,
    // недостающие страницы догружаются через onNeedMore по мере приближения окна к концу загруженного.
    totalCount?: number,
    hasMore?: boolean,
    loading?: boolean,
    isSelected?: (option: SelectOption) => boolean,
    onSelect: (option: SelectOption) => void,
    onNeedMore?: () => void,
};

// Виртуализированный список: в DOM только видимое окно строк (+overscan), spacer задаёт полную высоту.
const VirtualOptionsList = ({options, totalCount, hasMore, loading, isSelected, onSelect, onNeedMore}: VirtualOptionsListProps) => {
    const {t} = useTranslation();
    const scrollRef = useRef<HTMLDivElement>(null);
    const [scrollTop, setScrollTop] = useState(0);

    const total = totalCount ?? options.length;
    const start = Math.max(0, Math.floor(scrollTop / ROW_HEIGHT) - OVERSCAN);
    const end = Math.min(total, start + Math.ceil(VIEWPORT_HEIGHT / ROW_HEIGHT) + OVERSCAN * 2);

    // Окно ушло за подгруженные страницы (или подъехало вплотную) — попросить следующую
    useEffect(() => {
        if (hasMore && !loading && end >= options.length - OVERSCAN) {
            onNeedMore?.();
        }
    }, [end, options.length, hasMore, loading, onNeedMore]);

    // Сброс прокрутки при смене выборки (новый поиск)
    const firstOptionValue = options[0]?.value;
    useEffect(() => {
        if (scrollRef.current) scrollRef.current.scrollTop = 0;
        setScrollTop(0);
    }, [firstOptionValue, total]);

    if (total === 0 && !loading) {
        return <div className='vselect__empty'>{t('filter.noResults')}</div>;
    }

    return (
        <div ref={scrollRef}
             className='vselect__list'
             style={{height: VIEWPORT_HEIGHT}}
             onScroll={(e) => setScrollTop(e.currentTarget.scrollTop)}>
            <div className='vselect__spacer' style={{height: total * ROW_HEIGHT}}>
                {Array.from({length: Math.max(0, end - start)}, (_, i) => start + i).map(idx => {
                    const option = options[idx];
                    if (!option) {
                        return <div key={idx} className='vselect__row vselect__row--placeholder'
                                    style={{top: idx * ROW_HEIGHT, height: ROW_HEIGHT}}>
                            {t('common.loading')}
                        </div>;
                    }
                    return (
                        <div key={option.value}
                             className={'vselect__row' + (isSelected?.(option) ? ' vselect__row--selected' : '')}
                             style={{top: idx * ROW_HEIGHT, height: ROW_HEIGHT}}
                             title={option.title}
                             onClick={() => onSelect(option)}>
                            {option.title}
                        </div>
                    );
                })}
            </div>
        </div>
    );
}

export default VirtualOptionsList;
