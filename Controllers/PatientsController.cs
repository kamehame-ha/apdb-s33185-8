using apdb_8.DTOs;
using apdb_8.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace apdb_8.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class PatientsController : ControllerBase
    {
        private readonly Apdb8Context _context;

        public PatientsController(Apdb8Context context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> GetPatients([FromQuery] string? search)
        {
            var query = _context.Patients
                .Include(p => p.Admissions)
                    .ThenInclude(a => a.Ward)
                .Include(p => p.BedAssignments)
                    .ThenInclude(ba => ba.Bed)
                        .ThenInclude(b => b.BedType)
                .Include(p => p.BedAssignments)
                    .ThenInclude(ba => ba.Bed)
                        .ThenInclude(b => b.Room)
                            .ThenInclude(r => r.Ward)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var searchTerm = $"%{search}%";
                query = query.Where(p =>
                    EF.Functions.Like(p.FirstName, searchTerm) ||
                    EF.Functions.Like(p.LastName, searchTerm));
            }

            var patients = await query.Select(p => new
            {
                pesel = p.Pesel,
                firstName = p.FirstName,
                lastName = p.LastName,
                age = p.Age,
                sex = p.Sex ? "Male" : "Female",
                admissions = p.Admissions.Select(a => new
                {
                    id = a.Id,
                    admissionDate = a.AdmissionDate,
                    dischargeDate = a.DischargeDate,
                    ward = new
                    {
                        id = a.Ward.Id,
                        name = a.Ward.Name,
                        description = a.Ward.Description
                    }
                }).ToList(),
                bedAssignments = p.BedAssignments.Select(ba => new
                {
                    id = ba.Id,
                    from = ba.From,
                    to = ba.To,
                    bed = new
                    {
                        id = ba.Bed.Id,
                        bedType = new
                        {
                            id = ba.Bed.BedType.Id,
                            name = ba.Bed.BedType.Name,
                            description = ba.Bed.BedType.Description
                        },
                        room = new
                        {
                            id = ba.Bed.Room.Id,
                            hasTv = ba.Bed.Room.HasTv,
                            ward = new
                            {
                                id = ba.Bed.Room.Ward.Id,
                                name = ba.Bed.Room.Ward.Name,
                                description = ba.Bed.Room.Ward.Description
                            }
                        }
                    }
                }).ToList()
            }).ToListAsync();

            return Ok(patients);
        }

        [HttpPost("{pesel}/bedassignments")]
        public async Task<IActionResult> AssignBed(string pesel, [FromBody] AssignBedRequest request)
        {
            var patientExists = await _context.Patients.AnyAsync(p => p.Pesel == pesel);
            if (!patientExists)
            {
                return NotFound($"Nie znaleziono pacjenta o numerze PESEL: {pesel}.");
            }

            var availableBed = await _context.Beds
                .Include(b => b.Room)
                .Include(b => b.BedType)
                .Where(b => b.BedType.Name == request.BedType && b.Room.Ward.Name == request.Ward)
                .Where(b => !b.BedAssignments.Any(ba =>
                    ba.From < (request.To ?? DateTime.MaxValue) &&
                    (ba.To ?? DateTime.MaxValue) > request.From))
                .FirstOrDefaultAsync();

            if (availableBed == null)
            {
                return NotFound($"Nie udało się przypisać łóżka. Brak wolnych łóżek typu '{request.BedType}' na oddziale '{request.Ward}' we wskazanym terminie.");
            }

            var assignment = new BedAssignment
            {
                PatientPesel = pesel,
                BedId = availableBed.Id,
                From = request.From,
                To = request.To
            };

            _context.BedAssignments.Add(assignment);
            await _context.SaveChangesAsync();

            return StatusCode(201, assignment);
        }
    }
}
