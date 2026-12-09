using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Startup_IELTS.DTOs;
using Startup_IELTS.Models;

namespace Startup_IELTS.Controllers
{
    [ApiController]
    [AllowAnonymous]
    [Route("api/listening")]
    public class ListeningDictationController : Controller
    {
        private readonly StartupIeltsContext _db;
        private readonly IHttpClientFactory _httpClientFactory;
        public ListeningDictationController(StartupIeltsContext db, IHttpClientFactory httpClientFactory)
        {
            _db = db;
            _httpClientFactory = httpClientFactory;
        }
        [HttpGet("getdictations")]
        public async Task<IActionResult> GetAll()
        {
            var result = await _db.Listenings
                .AsNoTracking()
                .ToListAsync();

            return Ok(result);
        }

        [HttpGet("getListeningByName/{namebook}")]
        public async Task<IActionResult> GetByName(string namebook)
        {
            var listening = await _db.Listenings
                .Where(x => x.BookName.Contains(namebook))
                .ToListAsync();

            if (!listening.Any())
                return NotFound("Không tìm thấy bài Listening");

            return Ok(listening);
        }
        [HttpGet("getListeningDetailById/{listeningId}")]
        public async Task<IActionResult> GetListeningDetailById(int listeningId)
        {
            var listeningdetail = await _db.DetailLessons
                .Where(x => x.ListeningId == listeningId)
                .OrderBy(x => x.Position)
                .ToListAsync();

            var audioSrcLink = await _db.Listenings
                .Where(x => x.ListeningId == listeningId)
                .Select(x => x.AudioSrc)
                .FirstOrDefaultAsync();

            if (!listeningdetail.Any())
                return NotFound("Không tìm thấy bài Listening");

            return Ok(new
            {
                AudioSrc = audioSrcLink,
                DetailLessons = listeningdetail
            });
        }

    }
}
