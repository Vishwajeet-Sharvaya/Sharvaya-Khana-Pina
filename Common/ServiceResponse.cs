using System;
using System.Collections.Generic;

namespace SharvayaPetPooja.Common
{
    public class ServiceResponse<T>
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public List<string> Errors { get; set; } = new();
        public T? Data { get; set; }

        public static ServiceResponse<T> Ok(T data, string message = "") =>
            new() { Success = true, Data = data, Message = message };

        public static ServiceResponse<T> Fail(string message, List<string>? errors = null) =>
            new() { Success = false, Message = message, Errors = errors ?? new() };
    }

    public class ServiceResponse : ServiceResponse<bool>
    {
        public static ServiceResponse SuccessResult(string message = "") =>
            new() { Success = true, Data = true, Message = message };

        public static ServiceResponse FailureResult(string message, List<string>? errors = null) =>
            new() { Success = false, Data = false, Message = message, Errors = errors ?? new() };
    }
}
