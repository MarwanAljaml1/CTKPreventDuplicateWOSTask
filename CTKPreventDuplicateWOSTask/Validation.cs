using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;

namespace CTKPreventDuplicateWOSTask
{
    public class Validation : IPlugin
    {
        private const string EntityName = "msdyn_workorderservicetask";
        private const string WorkOrderField = "msdyn_workorder";
        private const string TaskTypeField = "msdyn_tasktype";

        public void Execute(IServiceProvider serviceProvider)
        {
            IPluginExecutionContext context =
                (IPluginExecutionContext)serviceProvider.GetService(typeof(IPluginExecutionContext));

            ITracingService tracing =
                (ITracingService)serviceProvider.GetService(typeof(ITracingService));

            IOrganizationServiceFactory serviceFactory =
                (IOrganizationServiceFactory)serviceProvider.GetService(typeof(IOrganizationServiceFactory));

            IOrganizationService service =
                serviceFactory.CreateOrganizationService(context.UserId);

            try
            {
                if (!string.Equals(context.MessageName, "Create", StringComparison.OrdinalIgnoreCase))
                    return;

                if (!string.Equals(context.PrimaryEntityName, EntityName, StringComparison.OrdinalIgnoreCase))
                    return;

                if (!context.InputParameters.Contains("Target") || !(context.InputParameters["Target"] is Entity))
                    return;

                if (context.Depth > 1)
                    return;

                Entity target = (Entity)context.InputParameters["Target"];

                tracing.Trace("=== PreventDuplicateWorkOrderServiceTaskByWorkOrder started ===");
                tracing.Trace("Target attributes: " + string.Join(", ", target.Attributes.Keys));

                EntityReference workOrderRef = target.GetAttributeValue<EntityReference>(WorkOrderField);
                EntityReference taskTypeRef = target.GetAttributeValue<EntityReference>(TaskTypeField);

                if (workOrderRef == null)
                {
                    tracing.Trace("Work Order is null on target. Field: " + WorkOrderField);
                    return;
                }

                if (taskTypeRef == null)
                {
                    tracing.Trace("Task Type is null on target. Field: " + TaskTypeField);
                    return;
                }

                tracing.Trace("Work Order Id: {0}", workOrderRef.Id);
                tracing.Trace("Task Type Id: {0}", taskTypeRef.Id);

                QueryExpression query = new QueryExpression(EntityName)
                {
                    ColumnSet = new ColumnSet("msdyn_workorderservicetaskid", WorkOrderField, TaskTypeField),
                    TopCount = 1,
                    NoLock = true
                };

                query.Criteria.AddCondition(WorkOrderField, ConditionOperator.Equal, workOrderRef.Id);
                query.Criteria.AddCondition(TaskTypeField, ConditionOperator.Equal, taskTypeRef.Id);
                query.Criteria.AddCondition("statecode", ConditionOperator.Equal, 0);

                EntityCollection existingRecords = service.RetrieveMultiple(query);

                tracing.Trace("Existing duplicate count found: {0}", existingRecords.Entities.Count);

                if (existingRecords.Entities.Count > 0)
                {
                    string taskTypeName = GetLookupName(taskTypeRef, existingRecords.Entities[0], TaskTypeField);
                    string workOrderName = !string.IsNullOrWhiteSpace(workOrderRef.Name)
                        ? workOrderRef.Name
                        : "selected Work Order";

                    throw new InvalidPluginExecutionException(
                        $"The task type '{taskTypeName}' is already added to this Work Order."
                    );
                }

                tracing.Trace("No duplicate found.");
            }
            catch (InvalidPluginExecutionException)
            {
                throw;
            }
            catch (Exception ex)
            {
                tracing.Trace("Error: {0}", ex.ToString());
                throw new InvalidPluginExecutionException(
                    "An error occurred while validating duplicate Work Order Service Task."
                );
            }
        }

        private string GetLookupName(EntityReference targetRef, Entity existingRecord, string attributeName)
        {
            if (targetRef != null && !string.IsNullOrWhiteSpace(targetRef.Name))
                return targetRef.Name;

            EntityReference existingRef = existingRecord.GetAttributeValue<EntityReference>(attributeName);
            if (existingRef != null && !string.IsNullOrWhiteSpace(existingRef.Name))
                return existingRef.Name;

            return "selected task type";
        }
    }
}
