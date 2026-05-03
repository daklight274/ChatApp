using ChatApp.Application.DTOs;
using ChatApp.Application.Interfaces;
using ChatApp.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;

namespace ChatApp.Application.Services
{
    public class AuthService : IAuthService
    {
        private readonly UserManager<User> _userManager;
        private readonly IConfiguration _config;

        public AuthService(UserManager<User> userManager, IConfiguration config)
        {
            _userManager = userManager;
            _config = config;
        }

        public async Task<AuthResultDto> RegisterAsync(
            string displayName, string email, string password)
        {
            var existing = await _userManager.FindByEmailAsync(email);
            if (existing != null)
                return new AuthResultDto(false, null, "Email đã được sử dụng.");

            var user = new User
            {
                DisplayName = displayName,
                UserName = email,
                Email = email
            };

            var result = await _userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                return new AuthResultDto(false, null, errors);
            }

            var token = GenerateToken(user);
            return new AuthResultDto(true, token, null);
        }

        public async Task<AuthResultDto> LoginAsync(string email, string password)
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
                return new AuthResultDto(false, null, "Email hoặc mật khẩu không đúng.");

            var isValid = await _userManager.CheckPasswordAsync(user, password);
            if (!isValid)
                return new AuthResultDto(false, null, "Email hoặc mật khẩu không đúng.");

            var token = GenerateToken(user);
            return new AuthResultDto(true, token, null);
        }

        private string GenerateToken(User user)
        {
            var secret = _config["Jwt:Secret"]
                ?? throw new InvalidOperationException("Thiếu JWT secret.");

            var claims = new[]
            {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id),
            new Claim(JwtRegisteredClaimNames.Email, user.Email!),
            new Claim("displayName", user.DisplayName),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                claims: claims,
                expires: DateTime.UtcNow.AddHours(
                    _config.GetValue<int>("Jwt:ExpiryHours")),
                signingCredentials: creds);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}
