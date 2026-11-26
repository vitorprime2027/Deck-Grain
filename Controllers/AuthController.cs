using DeckGrain.Data;
using DeckGrain.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace DeckGrain.Controllers
{
    public class AuthController : Controller
    {
        private readonly AppDbContext _context;

        public AuthController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public IActionResult Login() => View();

        [HttpGet]
        public IActionResult Cadastro() => View();


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cadastro(Cadastro dados)
        {
            if (ModelState.IsValid)
            {
                bool emailJaExiste = await _context.Usuarios.AnyAsync(u => u.Email == dados.Email);
                if (emailJaExiste)
                {
                    ModelState.AddModelError("Email", "Este e-mail já está em uso.");
                    return View(dados);
                }

                var novoUsuario = new Usuario
                {
                    Email = dados.Email,
                    Senha = dados.Senha,
                    Status = "Ativo",
                    DataCriacao = DateTime.UtcNow,
                    Perfil = new Perfil
                    {
                        Nome = dados.Nome
                    }
                };

                _context.Usuarios.Add(novoUsuario);
                await _context.SaveChangesAsync();

                return RedirectToAction("Index", "Home", new { usuarioId = novoUsuario.UsuarioId });
            }

            return View(dados);
        }

      
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(Login dados)
        {
            if (!ModelState.IsValid)
            {
                return View(dados);
            }

            var usuario = await _context.Usuarios
                .Include(u => u.Perfil)
                .FirstOrDefaultAsync(u =>
                    (u.Email == dados.EmailOuUsuario || (u.Perfil != null && u.Perfil.Nome == dados.EmailOuUsuario))
                    && u.Senha == dados.Senha);

            if (usuario == null)
            {
                ViewBag.ErroLogin = "E-mail/Usuário ou senha inválidos.";
                return View(dados);
            }

            string token = GerarTokenJwt(usuario);

            TempData["TokenEsperado"] = token;
            TempData["UsuarioIdPendente"] = usuario.UsuarioId;

            ViewBag.PedirCodigo = true;
            ViewBag.TokenConsole = token;

            return View(dados);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult VerificarCodigo(string codigoDigitado)
        {
            string? tokenEsperado = TempData["TokenEsperado"]?.ToString();
            int? usuarioId = TempData["UsuarioIdPendente"] as int?;

            if (tokenEsperado != null && usuarioId != null && codigoDigitado?.Trim() == tokenEsperado)
            {
                return RedirectToAction("Index", "Home", new { usuarioId = usuarioId });
            }

            ViewBag.ErroLogin = "Código inválido ou expirado. Tente fazer login novamente.";
            return View("Login");
        }

     
        [HttpPost("~/api/auth/token")]
        public async Task<IActionResult> GerarTokenPostman([FromBody] LoginPostmanRequest request)
        {
            var usuario = await _context.Usuarios
                .Include(u => u.Perfil)
                .FirstOrDefaultAsync(u => u.Email == request.Email);

            if (usuario == null)
            {
                return NotFound(new { mensagem = "Usuário não encontrado com esse e-mail." });
            }

            string token = GerarTokenJwt(usuario);

            return Ok(new
            {
                mensagem = "Token gerado com sucesso!",
                usuario = usuario.Perfil?.Nome ?? usuario.Email,
                token = token
            });
        }

     
        private string GerarTokenJwt(Usuario usuario)
        {
            var chaveSecreta = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("DeckGrain_Chave_Super_Secreta_2026_!@#"));
            var credenciais = new SigningCredentials(chaveSecreta, SecurityAlgorithms.HmacSha256);

            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, usuario.UsuarioId.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, usuario.Email),
                new Claim("nome", usuario.Perfil?.Nome ?? "Usuario")
            };

            var token = new JwtSecurityToken(
                issuer: "DeckGrain",
                audience: "DeckGrainUsers",
                claims: claims,
                expires: DateTime.UtcNow.AddHours(2),
                signingCredentials: credenciais
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }

    public class LoginPostmanRequest
    {
        public string Email { get; set; } = string.Empty;
    }
}
