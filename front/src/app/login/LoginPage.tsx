import {useEffect, useRef, useState, type FormEvent} from "react";
import {useNavigate} from "react-router-dom";
import axios from "axios";
import {Button, Form} from "react-bootstrap";
import {$host} from "../../api/Api";
import type {LoginRequestDto, LoginResponseDto} from "../../types/Auth";
import type {ResponseDto} from "../../types/Response";
import {AUTH_API_PATH, BASE_PAGE_ROUTE, TOKEN_KEY, WAREHOUSE_KEY} from "../../utils/consts";
import {useTranslation} from "../../i18n/locale";

const LoginPage = () => {

    const {t} = useTranslation();

    const navigate = useNavigate()
    const [login, setLogin] = useState('')
    const [password, setPassword] = useState('')
    const [error, setError] = useState('')
    const [isRegister, setIsRegister] = useState(false)
    const [loading, setLoading] = useState(false)
    const portalTried = useRef(false)

    // Гость портала: Traefik уже подставил подписанные X-Auth-* в запросы к этому домену.
    // Один раз пробуем обменять их на локальный JWT (бэк сам создаст гостю склад с демо-данными);
    // если портал не настроен или подписи нет — останется обычная форма логина.
    useEffect(() => {
        if (portalTried.current || localStorage.getItem(TOKEN_KEY)) return
        portalTried.current = true
        $host.post<ResponseDto<LoginResponseDto>>(AUTH_API_PATH + '/portal', {})
            .then(({data}) => {
                if (!data.hasError && data.response?.token) {
                    localStorage.setItem(TOKEN_KEY, data.response.token)
                    localStorage.removeItem(WAREHOUSE_KEY)
                    navigate(BASE_PAGE_ROUTE)
                }
            })
            .catch(() => { /* не портал или нет гостевой сессии — показываем форму */ })
    }, [navigate])

    const submit = async (e: FormEvent) => {
        e.preventDefault()
        setError('')
        setLoading(true)
        try {
            const request: LoginRequestDto = {login, password}
            // Регистрация создаёт пользователя и его первый склад, вход — только токен
            const {data} = await $host.post<ResponseDto<LoginResponseDto>>(
                AUTH_API_PATH + (isRegister ? '/register' : '/login'), request)
            if (!data.hasError && data.response?.token) {
                localStorage.setItem(TOKEN_KEY, data.response.token)
                // Склад прошлого пользователя в браузере не должен утечь новому логину:
                // без заголовка бэк возьмёт первый склад текущего пользователя
                localStorage.removeItem(WAREHOUSE_KEY)
                navigate(BASE_PAGE_ROUTE)
            } else {
                setError(data.errorMessage || t('login.invalidCredentials'))
            }
        }
        catch (e) {
            if (axios.isAxiosError(e) && e.response?.status === 401) {
                setError(t('login.invalidCredentials'))
            } else {
                setError(t('error.serverError'))
            }
        }
        finally {
            setLoading(false)
        }
    }

    return (
        <div className='d-flex justify-content-center align-items-center min-vh-100'>
            <div className='w-100 p-4' style={{maxWidth: 360}}>
                <h4 className='mb-4 text-center'>{t('login.title')}</h4>
                <Form onSubmit={submit}>
                    <Form.Group className='mb-3'>
                        <Form.Label>{t('login.login')}</Form.Label>
                        <Form.Control value={login} onChange={e => setLogin(e.target.value)}
                                      placeholder={t('login.loginPlaceholder')} autoFocus/>
                    </Form.Group>
                    <Form.Group className='mb-3'>
                        <Form.Label>{t('login.password')}</Form.Label>
                        <Form.Control type='password' value={password} onChange={e => setPassword(e.target.value)}
                                      placeholder={t('login.passwordPlaceholder')}/>
                    </Form.Group>
                    {error && <div className='text-danger mb-3'>{error}</div>}
                    <Button variant='dark' type='submit' className='w-100' disabled={loading}>
                        {isRegister ? t('login.registerSubmit') : t('login.submit')}
                    </Button>
                </Form>
                <div className='mt-3 text-center'>
                    <Button variant='link' type='button' onClick={() => { setIsRegister(!isRegister); setError('') }}>
                        {isRegister ? t('login.toLogin') : t('login.toRegister')}
                    </Button>
                </div>
            </div>
        </div>
    )
}

export default LoginPage
