import type {
    ItemComponentProps,
    ResourceEntity,
    UnitEntity,
    ClientEntity, PickerItem, ShipmentEntity, ShipmentItemEntity
} from "../../types/Entities";
import type {SelectOption} from "../../types/Filters";
import PureTextInput from "../../components/pure/controls/PureTextInput";
import PureDateInput from "../../components/pure/controls/PureDateInput";
import FieldComponent from "../../components/pure/controls/FieldComponent";
import {useContext, useEffect, useState} from "react";
import {
    BALANCE_API_PATH,
    BILLING_INVOICES_API_PATH,
    CLIENT_API_PATH,
    CRM_CLIENTS_API_PATH,
    RESOURCE_API_PATH,
    SHIPMENT_API_PATH,
    SHIPMENT_PAGE_ROUTE,
    UNIT_API_PATH
} from "../../utils/consts";
import ItemsGridComponent from "../../components/pure/ItemsGridComponent";
import {ModalContext} from "../../context/ModalContext";
import PureSelectInput from "../../components/pure/controls/PureSelectInput";
import {Button} from "react-bootstrap";
import {CheckCheck, Save, Trash2, Undo2} from "lucide-react";
import {$host, createItemApi} from "../../api/Api";
import {useNavigate} from "react-router-dom";
import {useQuery, useQueryClient} from "@tanstack/react-query";
import {gridKey, itemKey, useSelectOptions} from "../../api/queries";
import {validateDocument} from "../../utils/validation";
import {useTranslation} from "../../i18n/locale";

type ShipmentButtonsCode = 'save' | 'approve' | 'disApprove' | 'delete';

// Заголовок опции picker'а: label + сумма/клиент/sublabel (если ещё не в label) + статус
const pickerOptionTitle = (item: PickerItem): string => {
    const parts = [item.label || String(item.id)];
    const appendIfMissing = (value?: string | null) => {
        if (value && !parts.some(p => p.includes(String(value))))
            parts.push(String(value));
    };
    appendIfMissing(item.amount);
    appendIfMissing(item.client);
    appendIfMissing(item.sublabel);
    if (item.status)
        parts.push(`(${item.status})`);
    return parts.join(' · ');
}

const useDebouncedValue = (value: string, delayMs: number = 300): string => {
    const [debounced, setDebounced] = useState(value);
    useEffect(() => {
        const timer = setTimeout(() => setDebounced(value), delayMs);
        return () => clearTimeout(timer);
    }, [value, delayMs]);
    return debounced;
}

// Picker-список интеграций через прокси бэка; любая ошибка сети/401-ответа upstream → пустой список (UI деградирует)
const usePickerOptions = (apiPath: string, q: string) => {
    return useQuery<Array<PickerItem>>({
        queryKey: ['picker', apiPath, q],
        queryFn: async () => {
            try {
                const {data} = await $host.get(apiPath, {params: q ? {q} : undefined});
                const items = (data?.items ?? []) as Array<PickerItem>;
                return items
                    .filter(i => i.id !== undefined && i.id !== null && i.id !== '')
                    .map(i => ({...i, id: String(i.id)}));
            } catch {
                return [];
            }
        }
    });
}

const ShipmentItem = ({data, id, onChange}: ItemComponentProps<ShipmentEntity>) => {

    const {t} = useTranslation();

    const mContext = useContext(ModalContext)
    const queryClient = useQueryClient()

    const [nextId, setNextId] = useState<number>(-1)

    const {data: optionsResource = []} = useSelectOptions<ResourceEntity>(RESOURCE_API_PATH)
    const {data: optionsUnit = []} = useSelectOptions<UnitEntity>(UNIT_API_PATH)
    const {data: optionsClient = []} = useSelectOptions<ClientEntity>(CLIENT_API_PATH)

    // Picker'ы CRM-клиента и счёта billing: загрузка при монтировании, перезагрузка при смене фильтра (с дебаунсом)
    const [crmFilter, setCrmFilter] = useState('')
    const [invoiceFilter, setInvoiceFilter] = useState('')
    const debouncedCrmFilter = useDebouncedValue(crmFilter)
    const debouncedInvoiceFilter = useDebouncedValue(invoiceFilter)
    const {data: crmPickerItems = []} = usePickerOptions(CRM_CLIENTS_API_PATH, debouncedCrmFilter)
    const {data: invoicePickerItems = []} = usePickerOptions(BILLING_INVOICES_API_PATH, debouncedInvoiceFilter)

    const toPickerOptions = (items: Array<PickerItem>): Array<SelectOption> => [
        {value: '', title: t('shipment.notSpecified')},
        ...items.map(i => ({value: String(i.id), title: pickerOptionTitle(i)}))
    ]
    const optionsCrmClient = toPickerOptions(crmPickerItems)
    const optionsInvoice = toPickerOptions(invoicePickerItems)

    // Сохранённое значение, отсутствующее в текущей выборке, остаётся отдельной опцией (PureSelectInput её рендерит)
    const pickerSelected = (current: string | null | undefined, options: Array<SelectOption>): SelectOption => {
        const value = current ?? ''
        return options.find(o => o.value === value) ?? {value, title: value || t('shipment.notSpecified')};
    }

    const [buttons, setButtons] = useState<Array<ShipmentButtonsCode>>([]);

    const {save, changeState, deleteItems} = createItemApi<ShipmentEntity>(SHIPMENT_API_PATH, mContext, 'Edit');
    const navigate = useNavigate()

    // После мутаций обновляем списки отгрузок и баланс (подписание меняет остатки)
    const invalidateQueries = (withBalance: boolean = false) => {
        queryClient.invalidateQueries({queryKey: gridKey(SHIPMENT_API_PATH)})
        queryClient.invalidateQueries({queryKey: itemKey(SHIPMENT_API_PATH)})
        if (withBalance)
            queryClient.invalidateQueries({queryKey: gridKey(BALANCE_API_PATH)})
    }

    // Перед сохранением проверяем заполненность документа
    const validate = (): boolean => {
        if (data === undefined)
            return false;
        const error = validateDocument({number: data.number, date: data.date, items: data.shipmentItems});
        if (error !== null) {
            mContext?.setModal({header: t('common.error'), content: error, buttonText: t('common.ok'),
                onClose: () => mContext?.setModal(null)})
            return false;
        }
        return true;
    }

    useEffect(() => {
        if(id === 0) {
            setButtons(['save', 'approve']);
        }
        else if (data?.isApprove)
        {
            setButtons(['disApprove'])
        }
        else if (data !== undefined)
        {
            setButtons(['save', 'approve', 'delete'])
        }
        else
        {
            setButtons([])
        }
    }, [data, id])

    const buttonsTemplate: Array<{ code: ShipmentButtonsCode, className: string, variant: string, text: string, icon: React.ReactNode, onClick: () => void}> = [
        {code: 'save', className: 'me-2', variant: 'outline-dark', text: t('common.save'), icon: <Save size={16} />, onClick: () => {
                if (!validate()) return;
                save(data!).then(res => {
                    if(res !== (id ?? 0) && res !== undefined )
                        navigate(SHIPMENT_PAGE_ROUTE + '/' + res);
                    else if(res !== undefined) navigate(SHIPMENT_PAGE_ROUTE)
                    if (res !== undefined) invalidateQueries();
                } )
            } },
        {code: 'approve', className: 'me-2', variant: 'outline-success', text: t('shipment.saveAndApprove'), icon: <CheckCheck size={16} />, onClick: () => {
                if (!validate()) return;
                save(data!).then(res => {
                        if (res !== undefined) changeState(res, 'approve')
                            .then(() => { onChange({...data!, isApprove: true}); invalidateQueries(true); })
                    }
                )
            } },
        {code: 'disApprove', className: 'me-2', variant: 'outline-dark', text: t('shipment.revoke'), icon: <Undo2 size={16} />, onClick: () => {
                changeState(id, 'disApprove')
                    .then(() => { onChange({...data!, isApprove: false}); invalidateQueries(true); } )
            } },
        {code: 'delete', className: '', variant: 'outline-danger', text: t('common.delete'), icon: <Trash2 size={16} />, onClick: () => {
                mContext?.setModal({
                    header: t('shipment.deleteTitle'),
                    content: t('shipment.deleteConfirm', {number: data?.number ?? ''}),
                    buttonText: t('common.delete'),
                    cancelText: t('common.cancel'),
                    onClose: () => {
                        mContext?.setModal(null);
                        deleteItems(id).then(() => { invalidateQueries(); navigate(SHIPMENT_PAGE_ROUTE); });
                    },
                    onCancel: () => mContext?.setModal(null)
                })
            }},
    ]

   return (
       <>
           <div className='page-toolbar mb-3'>
               {buttonsTemplate?.map(b => {
                       const button = buttons.find(x => x === b.code);
                       if (button)
                           return <Button key={b.code} className={b.className} variant={b.variant}
                                          onClick={() => b.onClick()}>{b.icon}{b.text}</Button>
                       else
                           return null;
                   }
               )}
           </div>
           <FieldComponent name={t('common.number')} >
               <PureTextInput value={data?.number ?? ''} onChange={ (e) => onChange({...data!, number: e}) }
                          id={t('common.number')} placeholder={t('common.enterNumber')} />
           </FieldComponent>
           <FieldComponent name={t('common.date')} >
               <PureDateInput value={data?.date} onChange={ (e) => { onChange({...data!, date: e}) } } />
           </FieldComponent>
           <FieldComponent name={t('common.client')} >
               <PureSelectInput options={optionsClient} onChange={(e) => { onChange({...data!, clientId: +e})} }
                                selected={{value:data?.clientId?.toString() ?? '', title: data?.clientName ?? t('filter.notSelected')}}
               />
           </FieldComponent>
           <FieldComponent name={t('shipment.crmClient')} >
               <>
                   <PureTextInput value={crmFilter} onChange={setCrmFilter}
                                  id="crmClientFilter" placeholder={t('shipment.pickerSearch')} />
                   <PureSelectInput options={optionsCrmClient} onChange={(e) => { onChange({...data!, crmClientId: e})} }
                                    selected={pickerSelected(data?.crmClientId, optionsCrmClient)}
                   />
               </>
           </FieldComponent>
           <FieldComponent name={t('shipment.invoice')} >
               <>
                   <PureTextInput value={invoiceFilter} onChange={setInvoiceFilter}
                                  id="invoiceFilter" placeholder={t('shipment.pickerSearch')} />
                   <PureSelectInput options={optionsInvoice} onChange={(e) => { onChange({...data!, invoiceId: e})} }
                                    selected={pickerSelected(data?.invoiceId, optionsInvoice)}
                   />
               </>
           </FieldComponent>
           <ItemsGridComponent<ShipmentItemEntity> items={data?.shipmentItems ?? []}
                               onChange={(items) => {onChange({...data!, shipmentItems: items})}}
                               nextId={nextId} setNextId={(id) => {setNextId(id)}}
                               columns={[
                                   {id: 'resource', type: 'select', title: t('common.resource'), field: 'resourceId', source: 'resource', options: optionsResource},
                                   {id: 'unit', type: 'select', title: t('common.unit'), field: 'unitId', source: 'unit', options: optionsUnit},
                                   {id: 'quantity', type: 'number', title: t('common.quantity'), field: 'quantity', options: []},
                               ]} />
       </>
   )
}

export default ShipmentItem
