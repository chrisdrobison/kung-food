using FluentResults;

namespace KungFood.Application.Calendar;

public sealed class CalendarFeedAlreadyOn() : Error("the household's calendar feed is already on");
