using System;
using System.Threading.Tasks;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace Chameleon.Core
{
    // A request owns the allocation data, never the scene or the NetworkManager.
    // Only the menu can consume the current request and start a transport.
    internal sealed class RelayRequest
    {
        private const string ConnectionType = "dtls";
        private const int CodeLength = 6;
        private static Task _signIn;
        private readonly Task _operation;
        private bool _cancelled;
        private RelayServerData _server;

        internal static bool Linked => Guid.TryParse(Application.cloudProjectId, out var id) && id != Guid.Empty;
        internal bool Hosting { get; }
        internal string Code { get; private set; }
        internal string Error { get; private set; }
        internal bool Completed => _operation.IsCompleted;

        internal static bool TryCode(string input, out string code)
        {
            code = "";
            if (string.IsNullOrWhiteSpace(input)) return false;
            var value = new char[CodeLength];
            int count = 0;
            foreach (char c in input)
            {
                if (char.IsWhiteSpace(c) || c == '-') continue;
                if (count == CodeLength || !(c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z' || c >= '0' && c <= '9'))
                    return false;
                value[count++] = char.ToUpperInvariant(c);
            }
            if (count != CodeLength) return false;
            code = new string(value);
            return true;
        }

        internal RelayRequest(bool hosting, string code)
        {
            Hosting = hosting;
            Code = code;
            _operation = PrepareAsync();
        }

        internal void Cancel() => _cancelled = true;

        internal void Configure(UnityTransport transport)
        {
            if (_cancelled || !Completed || Error != null) throw new InvalidOperationException("Relay request is not ready.");
            transport.UseWebSockets = false;
            transport.SetRelayServerData(_server);
        }

        private static async Task SignInAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                var options = new InitializationOptions();
                // Play Mode and a build on the same PC need separate cached identities.
                if (Application.isEditor) options.SetProfile("editor");
                await UnityServices.InitializeAsync(options);
            }

            var auth = AuthenticationService.Instance;
            if (auth.IsExpired) auth.SignOut();
            if (!auth.IsSignedIn) await auth.SignInAnonymouslyAsync();
        }

        private async Task PrepareAsync()
        {
            try
            {
                // Authentication belongs to UGS, so a quick retry can share an unfinished sign-in.
                if (_signIn == null || _signIn.IsCompleted) _signIn = SignInAsync();
                await _signIn;
                if (_cancelled) return;

                var relay = RelayService.Instance;
                if (Hosting)
                {
                    var allocation = await relay.CreateAllocationAsync(LobbyState.Capacity - 1);
                    if (_cancelled) return;
                    string code = await relay.GetJoinCodeAsync(allocation.AllocationId);
                    if (_cancelled) return;
                    if (!TryCode(code, out var normalized))
                    {
                        Error = "Relay не выдал код комнаты. Создай комнату ещё раз.";
                        return;
                    }
                    Code = normalized;
                    _server = AllocationUtils.ToRelayServerData(allocation, ConnectionType);
                }
                else
                {
                    var allocation = await relay.JoinAllocationAsync(Code);
                    if (_cancelled) return;
                    _server = AllocationUtils.ToRelayServerData(allocation, ConnectionType);
                }
            }
            catch (RelayServiceException error)
            {
                Error = error.Reason switch
                {
                    RelayExceptionReason.JoinCodeNotFound or RelayExceptionReason.AllocationNotFound =>
                        "Комната закрыта или код неверный. Запроси код у хоста.",
                    RelayExceptionReason.RateLimited => "Слишком много попыток. Попробуй чуть позже.",
                    RelayExceptionReason.InactiveProject or RelayExceptionReason.Forbidden =>
                        "Relay недоступен для этого проекта. Проверьте настройки Unity Cloud.",
                    _ => Hosting ? "Не удалось создать комнату. Проверь подключение к интернету." :
                        "Не удалось войти. Проверь код, подключение и свободные места."
                };
            }
            catch (AuthenticationException)
            {
                Error = "Не удалось войти в Unity Gaming Services. Попробуй ещё раз.";
            }
            catch (Exception error)
            {
                // Service messages can include invitation or allocation data.
                Debug.LogWarning($"[Camp] Relay: {error.GetType().Name}");
                Error = "Сервис комнат недоступен. Проверь интернет или выбери вход по адресу.";
            }
        }
    }
}
