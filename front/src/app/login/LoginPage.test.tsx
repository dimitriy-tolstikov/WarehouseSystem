import {beforeEach, describe, expect, it, vi} from 'vitest';
import {render, screen, waitFor} from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import {MemoryRouter} from 'react-router-dom';
import LoginPage from './LoginPage';
import {TOKEN_KEY} from '../../utils/consts';

// Мокаем API-слой, чтобы не ходить в сеть
const {postMock} = vi.hoisted(() => ({postMock: vi.fn()}));
vi.mock('../../api/Api', () => ({$host: {post: postMock}}));

const ok = (token: string) => Promise.resolve({data: {hasError: false, errorMessage: '', response: {token}}});

describe('LoginPage', () => {
    beforeEach(() => {
        postMock.mockReset();
        // По умолчанию portal-входа нет (не портал / нет гостевой сессии) — остаётся форма логина
        postMock.mockRejectedValue(new Error('no portal'));
        localStorage.clear();
    });

    it('рендерит форму входа', () => {
        render(<MemoryRouter><LoginPage/></MemoryRouter>);
        expect(screen.getByPlaceholderText('Введите логин')).toBeInTheDocument();
        expect(screen.getByPlaceholderText('Введите пароль')).toBeInTheDocument();
        expect(screen.getByRole('button', {name: 'Войти'})).toBeInTheDocument();
    });

    it('гость портала автоматически получает токен без формы', async () => {
        postMock.mockImplementation((url: string) =>
            url.includes('/portal') ? ok('portal-token') : Promise.reject(new Error('unexpected')));
        render(<MemoryRouter><LoginPage/></MemoryRouter>);

        await waitFor(() => expect(localStorage.getItem(TOKEN_KEY)).toBe('portal-token'));
        expect(postMock).toHaveBeenCalledWith('/Auth/portal', {});
    });

    it('при успешном входе сохраняет токен в localStorage', async () => {
        postMock.mockImplementation((url: string) =>
            url.includes('/portal') ? Promise.reject(new Error('no portal')) : ok('test-token'));
        render(<MemoryRouter><LoginPage/></MemoryRouter>);

        await userEvent.type(screen.getByPlaceholderText('Введите логин'), 'admin');
        await userEvent.type(screen.getByPlaceholderText('Введите пароль'), '12345');
        await userEvent.click(screen.getByRole('button', {name: 'Войти'}));

        await waitFor(() => expect(localStorage.getItem(TOKEN_KEY)).toBe('test-token'));
        expect(postMock).toHaveBeenCalledWith('/Auth/login', {login: 'admin', password: '12345'});
    });

    it('при ошибке входа показывает сообщение и не сохраняет токен', async () => {
        postMock.mockImplementation((url: string) =>
            url.includes('/portal')
                ? Promise.reject(new Error('no portal'))
                : Promise.resolve({data: {hasError: true, errorMessage: 'Неверный логин или пароль', response: null}}));
        render(<MemoryRouter><LoginPage/></MemoryRouter>);

        await userEvent.type(screen.getByPlaceholderText('Введите логин'), 'admin');
        await userEvent.type(screen.getByPlaceholderText('Введите пароль'), 'wrong');
        await userEvent.click(screen.getByRole('button', {name: 'Войти'}));

        expect(await screen.findByText('Неверный логин или пароль')).toBeInTheDocument();
        expect(localStorage.getItem(TOKEN_KEY)).toBeNull();
    });
});
