using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Warehouse.Contracts.Api.Request.Dtos;
using Warehouse.Contracts.Api.Response;
using Warehouse.Contracts.Api.Response.Dtos;
using Warehouse.Contracts.Application;
using Warehouse.Contracts.Exceptions;

namespace Warehouse.Api.Controllers;

/// <summary>
/// Аутентификация: вход в систему по логину и паролю
/// </summary>
[ApiController]
[Route("[controller]")]
[AllowAnonymous]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    /// <summary>
    /// Конструктор
    /// </summary>
    /// <param name="authService"></param>
    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    /// <summary>
    /// Войти в систему и получить JWT-токен
    /// </summary>
    /// <param name="request">Логин и пароль</param>
    /// <returns>JWT-токен или 401 при неверной паре логин/пароль</returns>
    /// <summary>
    /// Зарегистрировать нового пользователя: создаётся первый склад,
    /// возвращается JWT-токен (автовход)
    /// </summary>
    /// <param name="request">Логин и пароль</param>
    /// <returns>JWT-токен или ошибка, если логин занят</returns>
    [HttpPost("register")]
    public async Task<ActionResult> Register(LoginRequestDto request)
    {
        try
        {
            var token = await _authService.Register(request.Login, request.Password);
            return Ok(new ResponseDto<LoginResponseDto>(new LoginResponseDto(token)));
        }
        catch (UserException ex)
        {
            return BadRequest(new ErrorResponseDto(ex.Message));
        }
    }

    /// <summary>
    /// Вход гостя портала: заголовки X-Auth-* выставляет Traefik forwardAuth (sso)
    /// после того, как auth-сервис портала проверил гостевую сессию и подписал идентификатор.
    /// Новому гостю автоматически создаются локальная учётка, склад и демо-данные.
    /// </summary>
    /// <returns>JWT-токен локального пользователя или 401 при неверной подписи</returns>
    [HttpPost("portal")]
    public async Task<ActionResult> PortalLogin()
    {
        try
        {
            var token = await _authService.PortalLogin(
                Request.Headers["X-Auth-User-Id"].FirstOrDefault(),
                Request.Headers["X-Auth-User-Name"].FirstOrDefault(),
                Request.Headers["X-Auth-User-Email"].FirstOrDefault(),
                Request.Headers["X-Auth-Signature"].FirstOrDefault());
            return Ok(new ResponseDto<LoginResponseDto>(new LoginResponseDto(token)));
        }
        catch (UserException ex)
        {
            return Unauthorized(new ErrorResponseDto(ex.Message));
        }
    }

    [HttpPost("login")]
    public async Task<ActionResult> Login(LoginRequestDto request)
    {
        try
        {
            var token = await _authService.Login(request.Login, request.Password);
            return Ok(new ResponseDto<LoginResponseDto>(new LoginResponseDto(token)));
        }
        catch (UserException ex)
        {
            return Unauthorized(new ErrorResponseDto(ex.Message));
        }
    }
}
