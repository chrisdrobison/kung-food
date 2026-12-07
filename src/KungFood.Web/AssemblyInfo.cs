using Microsoft.AspNetCore.Mvc;

// The default error body of every action: RFC 9457 problem details.
[assembly: ProducesErrorResponseType(typeof(ProblemDetails))]
