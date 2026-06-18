using EwAPI;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Automation_API.Services
{
    public class ManufacturerPartApiDiscoveryService
    {
        private static readonly string[] Keywords =
        {
            "Manufacturer",
            "ManufacturerPart",
            "Part",
            "Catalog",
            "Library",
            "BOM",
            "Material",
            "Dialog",
            "Manager",
            "Selector"
        };

        private readonly IEwApplicationX application;

        public ManufacturerPartApiDiscoveryService(IEwApplicationX application)
        {
            this.application = application;
        }

        public ManufacturerPartApiDiscoveryResult Discover()
        {
            ManufacturerPartApiDiscoveryResult result = new ManufacturerPartApiDiscoveryResult();
            try
            {
                Assembly assembly = typeof(IEwApplicationX).Assembly;
                result.AssemblyPath = assembly.Location ?? string.Empty;
                result.AssemblyVersion = assembly.GetName().Version == null ? string.Empty : assembly.GetName().Version.ToString();

                List<Type> types = AppDomain.CurrentDomain.GetAssemblies()
                    .SelectMany(SafeGetTypes)
                    .Where(IsRelevantType)
                    .OrderByDescending(TypeScore)
                    .ThenBy(t => t.FullName, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                foreach (Type type in types)
                {
                    AddTypeMembers(result, type);
                }

                result.Success = true;
                result.Message = "Discovery completed.";
                LogDiscovery(result);
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = "Discovery failed: " + ex.Message;
                LogDiscovery(result);
            }

            return result;
        }

        public ManufacturerPartApiTestResult TestCall(ManufacturerPartApiTestRequest request)
        {
            request = request ?? new ManufacturerPartApiTestRequest();
            ManufacturerPartApiTestResult result = new ManufacturerPartApiTestResult
            {
                TypeName = request.TypeName ?? string.Empty,
                MemberName = request.MemberName ?? string.Empty,
                TestMode = request.TestMode ?? string.Empty
            };
            string mode = (request.TestMode ?? string.Empty).Trim();
            string testName = string.IsNullOrWhiteSpace(request.TestName) ? mode : request.TestName.Trim();
            result.TestName = testName;

            try
            {
                if (application == null)
                {
                    result.Message = "Could not connect to SOLIDWORKS Electrical.";
                    LogTest(result);
                    return result;
                }

                if (string.Equals(testName, "environmentManufacturerPartManager", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(mode, "ManufacturerPartManager.inspect", StringComparison.OrdinalIgnoreCase))
                {
                    TestEnvironmentManufacturerPartManager(result);
                }
                else if (string.Equals(testName, "globalManagerGetCount", StringComparison.OrdinalIgnoreCase))
                {
                    TestGlobalManagerGetCount(result);
                }
                else if (string.Equals(testName, "globalManagerGetArray", StringComparison.OrdinalIgnoreCase))
                {
                    TestGlobalManagerGetArray(result);
                }
                else if (string.Equals(testName, "globalManagerFindByManufacturerAndReference", StringComparison.OrdinalIgnoreCase))
                {
                    TestGlobalManagerFindByManufacturerAndReference(request, result);
                }
                else if (string.Equals(testName, "globalManagerFilters", StringComparison.OrdinalIgnoreCase))
                {
                    TestGlobalManagerFilters(result);
                }
                else if (string.Equals(testName, "projectManufacturerPartManager", StringComparison.OrdinalIgnoreCase))
                {
                    TestProjectManufacturerPartManager(result);
                }
                else if (string.Equals(testName, "contextualSelectorShow", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(mode, "DialogManufacturerPartSelector.show", StringComparison.OrdinalIgnoreCase))
                {
                    TestManufacturerPartSelectorShow(result);
                }
                else if (string.Equals(mode, "LibraryManager.inspect", StringComparison.OrdinalIgnoreCase))
                {
                    TestManagerGetter(result, "getEwLibraryManager");
                }
                else if (string.Equals(mode, "CommandManager.inspect", StringComparison.OrdinalIgnoreCase))
                {
                    TestManagerGetter(result, "getEwCommandManager");
                }
                else
                {
                    TestSafeReflectionCall(request, result);
                }
            }
            catch (Exception ex)
            {
                result.Called = true;
                result.Success = false;
                result.Exception = ex.Message;
                result.Message = "Test failed: " + ex.Message;
            }
            finally
            {
                LogTest(result);
            }

            return result;
        }

        private void TestManufacturerPartSelectorShow(ManufacturerPartApiTestResult result)
        {
            EwErrorCode errorCode = EwErrorCode.EW_UNDEFINED_ERROR;
            IEwDialogManufacturerPartSelectorX selector = application.getEwDialogManufacturerPartSelector(out errorCode);
            result.Called = true;
            result.Scope = "contextual selector";
            result.ReturnType = "IEwDialogManufacturerPartSelectorX";
            result.ReturnedObjectType = selector == null ? string.Empty : selector.GetType().FullName;
            result.ErrorCode = errorCode.ToString();
            if (errorCode != EwErrorCode.EW_NO_ERROR || selector == null)
            {
                result.Success = false;
                result.Message = "Selector getter failed: " + errorCode;
                return;
            }

            try
            {
                selector.setAllowMultiSelection(false);
            }
            catch
            {
            }

            object selected = selector.show(out errorCode);
            result.ErrorCode = errorCode.ToString();
            result.ReturnedObjectType = selected == null ? string.Empty : selected.GetType().FullName;
            result.Success = errorCode == EwErrorCode.EW_NO_ERROR;
            result.Message = result.Success
                ? "Contextual selector called; not global library. Manual confirmation required for which window opened."
                : "IEwDialogManufacturerPartSelectorX.show failed: " + errorCode;
        }

        private void TestEnvironmentManufacturerPartManager(ManufacturerPartApiTestResult result)
        {
            result.Called = true;
            result.Scope = "global catalog";
            object environment = GetEnvironment(result);
            if (environment == null)
            {
                result.Message = "Could not obtain IEwEnvironmentX.";
                return;
            }

            object manager = GetGlobalManufacturerPartManager(environment, result);
            result.ReturnedObjectType = manager == null ? string.Empty : manager.GetType().FullName;
            result.ReturnType = manager == null ? string.Empty : manager.GetType().Name;
            result.Success = manager != null;
            result.Message = manager == null
                ? "Environment did not return a global manufacturer part manager."
                : "Global IEwManufacturerPartManagerX obtained.";
            if (manager != null)
            {
                result.AvailableMembers = ListRelevantMembers(manager);
            }
        }

        private void TestGlobalManagerGetCount(ManufacturerPartApiTestResult result)
        {
            result.Called = true;
            result.Scope = "global catalog";
            object manager = GetGlobalManufacturerPartManager(GetEnvironment(result), result);
            if (manager == null)
            {
                result.Message = "Global manufacturer part manager unavailable.";
                return;
            }

            object count = InvokeByName(manager, "getCount", new object[0], out string errorCode, out string exception);
            result.ErrorCode = errorCode;
            result.Exception = exception;
            result.ReturnType = count == null ? string.Empty : count.GetType().FullName;
            result.Count = ToInt(count);
            result.Success = string.IsNullOrWhiteSpace(exception) && result.Count >= 0;
            result.Message = result.Success
                ? "Global catalog count returned."
                : "Could not call IEwManufacturerPartManagerX.getCount.";
        }

        private void TestGlobalManagerGetArray(ManufacturerPartApiTestResult result)
        {
            result.Called = true;
            result.Scope = "global catalog";
            object manager = GetGlobalManufacturerPartManager(GetEnvironment(result), result);
            if (manager == null)
            {
                result.Message = "Global manufacturer part manager unavailable.";
                return;
            }

            Array array = GetManufacturerPartArray(manager, result);
            result.ArrayLength = array == null ? 0 : array.Length;
            result.Success = array != null && string.IsNullOrWhiteSpace(result.Exception);
            result.Message = result.Success
                ? "Global catalog array returned."
                : "Could not call IEwManufacturerPartManagerX.getEwManufacturerPartArray.";
            AddFirstItems(result, array);
        }

        private void TestGlobalManagerFindByManufacturerAndReference(ManufacturerPartApiTestRequest request, ManufacturerPartApiTestResult result)
        {
            result.Called = true;
            result.Scope = "global catalog";
            object manager = GetGlobalManufacturerPartManager(GetEnvironment(result), result);
            if (manager == null)
            {
                result.Message = "Global manufacturer part manager unavailable.";
                return;
            }

            string manufacturer = request.Manufacturer ?? string.Empty;
            string reference = request.Reference ?? string.Empty;
            if (string.IsNullOrWhiteSpace(manufacturer) || string.IsNullOrWhiteSpace(reference))
            {
                Array sampleArray = GetManufacturerPartArray(manager, result);
                ManufacturerPartApiFirstItem sample = FirstReadableItem(sampleArray);
                manufacturer = sample == null ? manufacturer : sample.Manufacturer;
                reference = sample == null ? reference : sample.Reference;
            }

            if (string.IsNullOrWhiteSpace(manufacturer) || string.IsNullOrWhiteSpace(reference))
            {
                result.Message = "Manufacturer/reference were not provided and no sample item was available.";
                return;
            }

            MethodInfo method = FindMethod(manager.GetType(), "findByManufacturerAndReference");
            if (method == null)
            {
                result.Message = "findByManufacturerAndReference was not found on global manager.";
                return;
            }

            object[] args = BuildArgs(method, manufacturer, reference);
            object found = InvokeMethod(method, manager, args, out string errorCode, out string exception);
            result.ErrorCode = errorCode;
            result.Exception = exception;
            result.ReturnType = method.ReturnType.FullName;
            result.ReturnedObjectType = found == null ? string.Empty : found.GetType().FullName;
            result.Success = found != null && string.IsNullOrWhiteSpace(exception);
            result.Message = result.Success
                ? "findByManufacturerAndReference returned a part."
                : "findByManufacturerAndReference returned null or failed.";
            if (found != null)
            {
                result.FirstItems.Add(ReadPartItem(found));
            }
        }

        private void TestGlobalManagerFilters(ManufacturerPartApiTestResult result)
        {
            result.Called = true;
            result.Scope = "global catalog";
            object manager = GetGlobalManufacturerPartManager(GetEnvironment(result), result);
            if (manager == null)
            {
                result.Message = "Global manufacturer part manager unavailable.";
                return;
            }

            MethodInfo method = FindMethod(manager.GetType(), "newEwManufacturerPartFilters");
            if (method == null)
            {
                result.Message = "newEwManufacturerPartFilters was not found.";
                return;
            }

            object filters = InvokeMethod(method, manager, BuildArgs(method), out string errorCode, out string exception);
            result.ErrorCode = errorCode;
            result.Exception = exception;
            result.ReturnType = method.ReturnType.FullName;
            result.ReturnedObjectType = filters == null ? string.Empty : filters.GetType().FullName;
            result.Success = filters != null && string.IsNullOrWhiteSpace(exception);
            result.Message = result.Success
                ? "Filter object created in memory; no catalog data modified."
                : "Could not create filter object.";
            if (filters != null)
            {
                result.AvailableMembers = ListRelevantMembers(filters);
            }
        }

        private void TestProjectManufacturerPartManager(ManufacturerPartApiTestResult result)
        {
            result.Called = true;
            result.Scope = "project manufacturer parts (not global catalog)";
            object project = TryInvokeOutErrorMethod(application, "getEwProjectCurrent", out string projectError, out string projectException);
            if (project == null)
            {
                result.ErrorCode = projectError;
                result.Exception = projectException;
                result.Message = "No active project or project getter failed.";
                return;
            }

            MethodInfo method = project.GetType().GetMethods()
                .FirstOrDefault(m => m.Name.IndexOf("ManufacturerPartManager", StringComparison.OrdinalIgnoreCase) >= 0 && CanInvokeReadOnlyMethod(m));
            if (method == null)
            {
                result.Message = "Project manufacturer part manager getter not found. Project scope only.";
                result.AvailableMembers = ListRelevantMembers(project);
                return;
            }

            object manager = InvokeMethod(method, project, BuildArgs(method), out string errorCode, out string exception);
            result.ErrorCode = errorCode;
            result.Exception = exception;
            result.ReturnType = method.ReturnType.FullName;
            result.ReturnedObjectType = manager == null ? string.Empty : manager.GetType().FullName;
            result.Success = manager != null && string.IsNullOrWhiteSpace(exception);
            result.Message = result.Success
                ? "Project manufacturer part manager obtained; this is not global catalog."
                : "Project manufacturer part manager getter failed.";
            if (manager != null)
            {
                result.AvailableMembers = ListRelevantMembers(manager);
                object count = InvokeByName(manager, "getCount", new object[0], out _, out _);
                result.Count = ToInt(count);
            }
        }

        private void TestManagerGetter(ManufacturerPartApiTestResult result, string memberName)
        {
            result.Called = true;
            object target = application;
            object manager = TryInvokeOutErrorMethod(target, memberName, out string errorCode, out string exception);
            if (manager == null)
            {
                object environment = TryInvokeOutErrorMethod(application, "getEwEnvironment", out _, out _);
                target = environment;
                manager = TryInvokeOutErrorMethod(target, memberName, out errorCode, out exception);
            }

            result.MemberName = memberName;
            result.ErrorCode = errorCode;
            result.Exception = exception;
            result.ReturnedObjectType = manager == null ? string.Empty : manager.GetType().FullName;
            result.ReturnType = manager == null ? string.Empty : manager.GetType().Name;
            result.Success = manager != null && string.IsNullOrWhiteSpace(exception);
            result.Message = manager == null
                ? "Manager getter not found or returned null."
                : "Manager obtained. No UI method executed.";

            if (manager != null)
            {
                result.AvailableMembers = manager.GetType().GetMethods()
                    .Where(m => IsRelevantText(m.Name))
                    .Select(m => BuildSignature(m))
                    .Take(80)
                    .ToList();
            }
        }

        private void TestSafeReflectionCall(ManufacturerPartApiTestRequest request, ManufacturerPartApiTestResult result)
        {
            if (string.IsNullOrWhiteSpace(request.TypeName) || string.IsNullOrWhiteSpace(request.MemberName))
            {
                result.Message = "No type/member provided.";
                return;
            }

            if (IsUnsafeMemberName(request.MemberName))
            {
                result.Message = "Blocked unsafe member.";
                return;
            }

            MethodInfo method = typeof(IEwApplicationX).GetMethods()
                .FirstOrDefault(m => string.Equals(m.Name, request.MemberName, StringComparison.OrdinalIgnoreCase));
            if (method == null || !CanInvokeReadOnlyMethod(method))
            {
                result.Message = "Only safe parameterless/out-error getters are enabled for ad hoc tests.";
                return;
            }

            result.Called = true;
            object returned = TryInvokeOutErrorMethod(application, method.Name, out string errorCode, out string exception);
            result.ErrorCode = errorCode;
            result.Exception = exception;
            result.ReturnType = method.ReturnType.FullName;
            result.ReturnedObjectType = returned == null ? string.Empty : returned.GetType().FullName;
            result.Success = returned != null && string.IsNullOrWhiteSpace(exception);
            result.Message = result.Success ? "Safe getter called." : "Safe getter failed or returned null.";
        }

        private object GetEnvironment(ManufacturerPartApiTestResult result)
        {
            object environment = TryInvokeOutErrorMethod(application, "getEwEnvironment", out string errorCode, out string exception);
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                result.ErrorCode = errorCode;
            }

            if (!string.IsNullOrWhiteSpace(exception))
            {
                result.Exception = exception;
            }

            return environment;
        }

        private object GetGlobalManufacturerPartManager(object environment, ManufacturerPartApiTestResult result)
        {
            if (environment == null)
            {
                return null;
            }

            MethodInfo method = environment.GetType().GetMethods()
                .FirstOrDefault(m => m.Name.IndexOf("ManufacturerPartManager", StringComparison.OrdinalIgnoreCase) >= 0 && CanInvokeReadOnlyMethod(m));
            if (method == null)
            {
                result.AvailableMembers = ListRelevantMembers(environment);
                return null;
            }

            object manager = InvokeMethod(method, environment, BuildArgs(method), out string errorCode, out string exception);
            result.MemberName = method.Name;
            result.ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? result.ErrorCode : errorCode;
            result.Exception = string.IsNullOrWhiteSpace(exception) ? result.Exception : exception;
            return manager;
        }

        private static Array GetManufacturerPartArray(object manager, ManufacturerPartApiTestResult result)
        {
            if (manager == null)
            {
                return null;
            }

            MethodInfo method = FindMethod(manager.GetType(), "getEwManufacturerPartArray");
            if (method == null)
            {
                result.Message = "getEwManufacturerPartArray was not found.";
                return null;
            }

            object returned = InvokeMethod(method, manager, BuildArgs(method), out string errorCode, out string exception);
            result.ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? result.ErrorCode : errorCode;
            result.Exception = string.IsNullOrWhiteSpace(exception) ? result.Exception : exception;
            result.ReturnType = method.ReturnType.FullName;
            result.ReturnedObjectType = returned == null ? string.Empty : returned.GetType().FullName;
            return returned as Array;
        }

        private static void AddFirstItems(ManufacturerPartApiTestResult result, Array array)
        {
            if (array == null)
            {
                return;
            }

            int count = 0;
            foreach (object item in array)
            {
                if (count >= 10)
                {
                    break;
                }

                result.FirstItems.Add(ReadPartItem(item));
                count++;
            }
        }

        private static ManufacturerPartApiFirstItem FirstReadableItem(Array array)
        {
            if (array == null)
            {
                return null;
            }

            foreach (object item in array)
            {
                ManufacturerPartApiFirstItem first = ReadPartItem(item);
                if (!string.IsNullOrWhiteSpace(first.Manufacturer) && !string.IsNullOrWhiteSpace(first.Reference))
                {
                    return first;
                }
            }

            return null;
        }

        private static ManufacturerPartApiFirstItem ReadPartItem(object part)
        {
            return new ManufacturerPartApiFirstItem
            {
                Manufacturer = ReadPartString(part, "getManufacturer"),
                Reference = ReadPartString(part, "getReference"),
                Description = FirstNonEmpty(ReadPartDescription(part, "pt"), ReadPartDescription(part, "en")),
                Classification = ReadClassification(part)
            };
        }

        private static string ReadPartString(object part, string methodName)
        {
            object value = InvokeByName(part, methodName, null, out _, out _);
            return value == null ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private static string ReadPartDescription(object part, string language)
        {
            if (part == null)
            {
                return string.Empty;
            }

            MethodInfo method = FindMethod(part.GetType(), "getDescription");
            if (method == null)
            {
                return string.Empty;
            }

            object value = InvokeMethod(method, part, BuildArgs(method, language), out _, out _);
            return value == null ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private static string ReadClassification(object part)
        {
            object value = InvokeByName(part, "getClassificationID", new object[0], out _, out _);
            return value == null ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private static MethodInfo FindMethod(Type type, string name)
        {
            return type == null ? null : type.GetMethods().FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        private static object InvokeByName(object target, string methodName, object[] explicitArgs, out string errorCode, out string exception)
        {
            errorCode = string.Empty;
            exception = string.Empty;
            if (target == null)
            {
                return null;
            }

            MethodInfo method = FindMethod(target.GetType(), methodName);
            if (method == null)
            {
                exception = "Method not found: " + methodName;
                return null;
            }

            object[] args = explicitArgs ?? BuildArgs(method);
            return InvokeMethod(method, target, args, out errorCode, out exception);
        }

        private static object InvokeMethod(MethodInfo method, object target, object[] args, out string errorCode, out string exception)
        {
            errorCode = string.Empty;
            exception = string.Empty;
            try
            {
                object returned = method.Invoke(target, args);
                CaptureOutError(args, out errorCode);
                return returned;
            }
            catch (Exception ex)
            {
                CaptureOutError(args, out errorCode);
                exception = ex.InnerException == null ? ex.Message : ex.InnerException.Message;
                return null;
            }
        }

        private static object[] BuildArgs(MethodInfo method, params object[] values)
        {
            ParameterInfo[] parameters = method.GetParameters();
            object[] args = new object[parameters.Length];
            int valueIndex = 0;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].IsOut)
                {
                    args[i] = EwErrorCode.EW_UNDEFINED_ERROR;
                }
                else if (valueIndex < values.Length)
                {
                    args[i] = values[valueIndex++];
                }
                else if (parameters[i].ParameterType == typeof(string))
                {
                    args[i] = string.Empty;
                }
                else
                {
                    args[i] = parameters[i].ParameterType.IsValueType ? Activator.CreateInstance(parameters[i].ParameterType) : null;
                }
            }

            return args;
        }

        private static void CaptureOutError(object[] args, out string errorCode)
        {
            errorCode = string.Empty;
            if (args == null)
            {
                return;
            }

            foreach (object arg in args)
            {
                if (arg != null && arg.GetType().Name.IndexOf("EwErrorCode", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    errorCode = arg.ToString();
                    return;
                }
            }
        }

        private static int ToInt(object value)
        {
            if (value == null)
            {
                return -1;
            }

            int parsed;
            return int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out parsed)
                ? parsed
                : -1;
        }

        private static List<string> ListRelevantMembers(object target)
        {
            if (target == null)
            {
                return new List<string>();
            }

            return target.GetType().GetMethods()
                .Where(m => IsRelevantText(m.Name) || m.Name.IndexOf("Count", StringComparison.OrdinalIgnoreCase) >= 0 || m.Name.IndexOf("Array", StringComparison.OrdinalIgnoreCase) >= 0 || m.Name.IndexOf("Filter", StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(m => BuildSignature(m))
                .Distinct()
                .Take(120)
                .ToList();
        }

        private static string FirstNonEmpty(string first, string second)
        {
            return string.IsNullOrWhiteSpace(first) ? (second ?? string.Empty) : first;
        }

        private static object TryInvokeOutErrorMethod(object target, string methodName, out string errorCodeText, out string exceptionText)
        {
            errorCodeText = string.Empty;
            exceptionText = string.Empty;
            if (target == null || string.IsNullOrWhiteSpace(methodName))
            {
                return null;
            }

            try
            {
                MethodInfo method = target.GetType().GetMethods()
                    .FirstOrDefault(m => string.Equals(m.Name, methodName, StringComparison.OrdinalIgnoreCase) && CanInvokeReadOnlyMethod(m));
                if (method == null)
                {
                    return null;
                }

                ParameterInfo[] parameters = method.GetParameters();
                object[] args = parameters.Length == 0 ? new object[0] : new object[] { EwErrorCode.EW_UNDEFINED_ERROR };
                object returned = method.Invoke(target, args);
                if (args.Length > 0 && args[0] != null)
                {
                    errorCodeText = args[0].ToString();
                }

                return returned;
            }
            catch (Exception ex)
            {
                exceptionText = ex.InnerException == null ? ex.Message : ex.InnerException.Message;
                return null;
            }
        }

        private static bool CanInvokeReadOnlyMethod(MethodInfo method)
        {
            if (method == null || IsUnsafeMemberName(method.Name))
            {
                return false;
            }

            ParameterInfo[] parameters = method.GetParameters();
            if (parameters.Length == 0)
            {
                return IsSafeGetterName(method.Name);
            }

            return parameters.Length == 1
                && parameters[0].IsOut
                && parameters[0].ParameterType.FullName != null
                && parameters[0].ParameterType.FullName.IndexOf("EwErrorCode", StringComparison.OrdinalIgnoreCase) >= 0
                && IsSafeGetterName(method.Name);
        }

        private static bool IsSafeGetterName(string name)
        {
            return name != null
                && (name.StartsWith("get", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("find", StringComparison.OrdinalIgnoreCase)
                    || name.IndexOf("Manager", StringComparison.OrdinalIgnoreCase) >= 0
                    || name.IndexOf("Dialog", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static bool IsUnsafeMemberName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return true;
            }

            string[] unsafeWords = { "create", "delete", "remove", "update", "set", "import", "save", "add", "insert", "new" };
            return unsafeWords.Any(word => name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static void AddTypeMembers(ManufacturerPartApiDiscoveryResult result, Type type)
        {
            foreach (MemberInfo member in type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
            {
                if (member.MemberType != MemberTypes.Method && member.MemberType != MemberTypes.Property)
                {
                    continue;
                }

                if (!IsRelevantText(type.Name) && !IsRelevantText(member.Name))
                {
                    continue;
                }

                MethodInfo method = member as MethodInfo;
                PropertyInfo property = member as PropertyInfo;
                string signature = method != null ? BuildSignature(method) : BuildSignature(property);
                result.Items.Add(new ManufacturerPartApiDiscoveryItem
                {
                    TypeName = type.FullName,
                    MemberName = member.Name,
                    MemberKind = member.MemberType.ToString(),
                    Signature = signature,
                    ReturnType = method != null ? method.ReturnType.FullName : (property == null ? string.Empty : property.PropertyType.FullName),
                    Parameters = method == null ? string.Empty : string.Join(", ", method.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name)),
                    Score = TypeScore(type) + TextScore(member.Name),
                    Notes = CanInvokeReadOnlyMethod(method) ? "Safe getter candidate" : string.Empty
                });
            }
        }

        private static string BuildSignature(MethodInfo method)
        {
            if (method == null)
            {
                return string.Empty;
            }

            return method.ReturnType.Name + " " + method.Name + "("
                + string.Join(", ", method.GetParameters().Select(p => (p.IsOut ? "out " : string.Empty) + p.ParameterType.Name.Replace("&", string.Empty) + " " + p.Name))
                + ")";
        }

        private static string BuildSignature(PropertyInfo property)
        {
            return property == null ? string.Empty : property.PropertyType.Name + " " + property.Name;
        }

        private static bool IsRelevantType(Type type)
        {
            if (type == null || type.FullName == null)
            {
                return false;
            }

            return type.FullName.StartsWith("EwAPI.", StringComparison.OrdinalIgnoreCase)
                && (IsRelevantText(type.Name)
                    || type.Name.IndexOf("IEwApplicationX", StringComparison.OrdinalIgnoreCase) >= 0
                    || type.Name.IndexOf("IEwEnvironmentX", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static bool IsRelevantText(string value)
        {
            return !string.IsNullOrWhiteSpace(value)
                && Keywords.Any(keyword => value.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static int TypeScore(Type type)
        {
            int score = TextScore(type == null ? string.Empty : type.Name);
            string name = type == null ? string.Empty : type.Name;
            if (name.IndexOf("ManufacturerPart", StringComparison.OrdinalIgnoreCase) >= 0) score += 50;
            if (name.IndexOf("DialogManufacturerPartSelector", StringComparison.OrdinalIgnoreCase) >= 0) score += 40;
            if (name.IndexOf("Manager", StringComparison.OrdinalIgnoreCase) >= 0) score += 20;
            return score;
        }

        private static int TextScore(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return 0;
            }

            return Keywords.Where(keyword => value.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                .Sum(keyword => string.Equals(keyword, "ManufacturerPart", StringComparison.OrdinalIgnoreCase) ? 25 : 10);
        }

        private static IEnumerable<Type> SafeGetTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch
            {
                return new Type[0];
            }
        }

        private static void LogDiscovery(ManufacturerPartApiDiscoveryResult result)
        {
            try
            {
                string text =
                    "---- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " ----" + Environment.NewLine +
                    "action=discoverManufacturerPartApi" + Environment.NewLine +
                    "assemblyPath=" + result.AssemblyPath + Environment.NewLine +
                    "assemblyVersion=" + result.AssemblyVersion + Environment.NewLine +
                    "success=" + result.Success + Environment.NewLine +
                    "message=" + result.Message + Environment.NewLine +
                    "typesFound=" + result.Items.Select(i => i.TypeName).Distinct().Count().ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "membersFound=" + result.Items.Count.ToString(CultureInfo.InvariantCulture) + Environment.NewLine;
                AppendLog(text);
            }
            catch
            {
            }
        }

        private static void LogTest(ManufacturerPartApiTestResult result)
        {
            try
            {
                string text =
                    "---- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " ----" + Environment.NewLine +
                    "action=testManufacturerPartApiCall" + Environment.NewLine +
                    "testName=" + result.TestName + Environment.NewLine +
                    "scope=" + result.Scope + Environment.NewLine +
                    "typeName=" + result.TypeName + Environment.NewLine +
                    "memberName=" + result.MemberName + Environment.NewLine +
                    "testMode=" + result.TestMode + Environment.NewLine +
                    "called=" + result.Called + Environment.NewLine +
                    "success=" + result.Success + Environment.NewLine +
                    "returnType=" + result.ReturnType + Environment.NewLine +
                    "returnedObjectType=" + result.ReturnedObjectType + Environment.NewLine +
                    "errorCode=" + result.ErrorCode + Environment.NewLine +
                    "count=" + result.Count.ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "arrayLength=" + result.ArrayLength.ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "firstItem=" + FormatFirstItem(result.FirstItems.FirstOrDefault()) + Environment.NewLine +
                    "methods=" + string.Join(" | ", result.AvailableMembers.Take(30)) + Environment.NewLine +
                    "message=" + result.Message + Environment.NewLine +
                    "exception=" + result.Exception + Environment.NewLine;
                AppendLog(text);
            }
            catch
            {
            }
        }

        private static void AppendLog(string text)
        {
            string folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SKA",
                "Automation_API");
            Directory.CreateDirectory(folder);
            File.AppendAllText(Path.Combine(folder, "manufacturer-part-api-discovery.log"), text);
        }

        private static string FormatFirstItem(ManufacturerPartApiFirstItem item)
        {
            if (item == null)
            {
                return string.Empty;
            }

            return item.Manufacturer + " / " + item.Reference + " / " + item.Description + " / " + item.Classification;
        }
    }

    public class ManufacturerPartApiDiscoveryResult
    {
        public bool Success { get; set; }
        public string AssemblyPath { get; set; }
        public string AssemblyVersion { get; set; }
        public string Message { get; set; }
        public List<ManufacturerPartApiDiscoveryItem> Items { get; set; }

        public ManufacturerPartApiDiscoveryResult()
        {
            AssemblyPath = string.Empty;
            AssemblyVersion = string.Empty;
            Message = string.Empty;
            Items = new List<ManufacturerPartApiDiscoveryItem>();
        }
    }

    public class ManufacturerPartApiDiscoveryItem
    {
        public string TypeName { get; set; }
        public string MemberName { get; set; }
        public string MemberKind { get; set; }
        public string Signature { get; set; }
        public string ReturnType { get; set; }
        public string Parameters { get; set; }
        public int Score { get; set; }
        public string Notes { get; set; }
    }

    public class ManufacturerPartApiTestRequest
    {
        public string TypeName { get; set; }
        public string MemberName { get; set; }
        public string TestMode { get; set; }
        public string TestName { get; set; }
        public string Manufacturer { get; set; }
        public string Reference { get; set; }
    }

    public class ManufacturerPartApiTestResult
    {
        public string TypeName { get; set; }
        public string MemberName { get; set; }
        public string TestMode { get; set; }
        public string TestName { get; set; }
        public string Scope { get; set; }
        public bool Called { get; set; }
        public bool Success { get; set; }
        public string ReturnType { get; set; }
        public string ReturnedObjectType { get; set; }
        public string ErrorCode { get; set; }
        public string Message { get; set; }
        public string Exception { get; set; }
        public int Count { get; set; }
        public int ArrayLength { get; set; }
        public List<ManufacturerPartApiFirstItem> FirstItems { get; set; }
        public List<string> AvailableMembers { get; set; }

        public ManufacturerPartApiTestResult()
        {
            TypeName = string.Empty;
            MemberName = string.Empty;
            TestMode = string.Empty;
            TestName = string.Empty;
            Scope = string.Empty;
            ReturnType = string.Empty;
            ReturnedObjectType = string.Empty;
            ErrorCode = string.Empty;
            Message = string.Empty;
            Exception = string.Empty;
            Count = -1;
            ArrayLength = 0;
            FirstItems = new List<ManufacturerPartApiFirstItem>();
            AvailableMembers = new List<string>();
        }
    }

    public class ManufacturerPartApiFirstItem
    {
        public string Manufacturer { get; set; }
        public string Reference { get; set; }
        public string Description { get; set; }
        public string Classification { get; set; }
    }
}
