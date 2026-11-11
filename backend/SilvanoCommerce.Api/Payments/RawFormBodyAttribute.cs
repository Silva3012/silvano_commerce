using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace SilvanoCommerce.Api.Payments
{
    /// <summary>
    /// Stops MVC reading a form-encoded body during model binding, so the action can read it raw. Needed for payment
    /// notifications: the signature covers the fields in the order the gateway sent them, which the parsed form
    /// doesn't promise to keep. (The pattern Microsoft documents for streaming request bodies.)
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public class RawFormBodyAttribute : Attribute, IResourceFilter
    {
        public void OnResourceExecuting(ResourceExecutingContext context)
        {
            context.ValueProviderFactories.RemoveType<FormValueProviderFactory>();
            context.ValueProviderFactories.RemoveType<FormFileValueProviderFactory>();
            context.ValueProviderFactories.RemoveType<JQueryFormValueProviderFactory>();
        }

        public void OnResourceExecuted(ResourceExecutedContext context)
        {
        }
    }
}
