import {useQuery, useQueryClient} from "@tanstack/react-query";
import {Plus, Warehouse} from "lucide-react";
import {$host} from "../../api/Api";
import type {WarehouseEntity} from "../../types/Entities";
import type {ResponseDto, ResponseGridDto} from "../../types/Response";
import {MAX_PAGE_SIZE, WAREHOUSE_API_PATH, WAREHOUSE_KEY} from "../../utils/consts";
import {useTranslation} from "../../i18n/locale";

// Селектор текущего склада: бэк по заголовку X-Warehouse-Id отдаёт только данные этого склада.
// При смене склада кэш react-query чистится целиком — его ключи склад не учитывают,
// а оставлять данные предыдущего склада в гридах нельзя.
const WarehouseSelector = () => {
    const {t} = useTranslation();
    const queryClient = useQueryClient();

    const {data: warehouses} = useQuery<Array<WarehouseEntity>>({
        queryKey: ['warehouses'],
        queryFn: async () => {
            const {data} = await $host.post<ResponseGridDto<WarehouseEntity>>(
                WAREHOUSE_API_PATH + '/getAll', {page: 1, pageSize: MAX_PAGE_SIZE, filters: []});
            return data.response?.items ?? [];
        },
    });

    const switchWarehouse = (id: string) => {
        if (!id) return;
        localStorage.setItem(WAREHOUSE_KEY, id);
        queryClient.clear();
    };

    const createWarehouse = async () => {
        const name = window.prompt(t('menu.warehouseNamePrompt'));
        if (!name?.trim()) return;
        const {data} = await $host.post<ResponseDto<number>>(WAREHOUSE_API_PATH + '/EditItem',
            {id: 0, name: name.trim(), isArchive: false, ownerUserId: 0});
        if (!data.hasError && data.response) {
            localStorage.setItem(WAREHOUSE_KEY, String(data.response));
            queryClient.clear();
        }
    };

    const currentId = localStorage.getItem(WAREHOUSE_KEY)
        ?? (warehouses && warehouses.length > 0 ? String(warehouses[0].id) : '');

    return (
        <div className='px-3 py-2'>
            <div className='d-flex align-items-center gap-2 mb-1'>
                <Warehouse size={16} />
                <span>{t('menu.warehouseLabel')}</span>
            </div>
            <select className='form-select form-select-sm'
                    aria-label={t('menu.warehouseLabel')}
                    value={currentId}
                    onChange={e => switchWarehouse(e.target.value)}>
                {(warehouses ?? []).map(w => (
                    <option key={w.id} value={w.id}>{w.name}</option>
                ))}
            </select>
            <button type='button'
                    className='btn btn-outline-dark btn-sm LeftMenu__new-warehouse d-flex align-items-center gap-1'
                    onClick={createWarehouse}>
                <Plus size={14}/>
                {t('menu.newWarehouse')}
            </button>
        </div>
    );
};

export default WarehouseSelector;
