using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using VerticalLiftWorker.PLCCommunication;
using VLS.PLCTags;

namespace VLS.PLCEquipment
{
    public class EquipementManager
    {
        private string GetTagAddress(string tagName)
        {
            var tag = new PlCTagList(GlobalData.ConnectionString).GetTag(tagName)
                ?? throw new InvalidOperationException($"PLC operation '{tagName}' was not found in NewPlcTags.");

            if (string.IsNullOrWhiteSpace(tag.Tag))
                throw new InvalidOperationException($"PLC operation '{tagName}' has no Tags address in NewPlcTags.");

            return tag.Tag;
        }

        public void WriteExtractorCommand(string tagName, object value) {
            switch (value) {

                    case string stringValue:
                        PLCTags.PLCTags.WriteTag(GetTagAddress(tagName), (string)value, tagName);
                        break;
                     
                    case bool boolValue:
                        PLCTags.PLCTags.WriteTag(GetTagAddress(tagName), (bool)value, tagName);
                        break;

                    case int intValue:
                        PLCTags.PLCTags.WriteTag(GetTagAddress(tagName), checked((short)intValue), tagName);
                        break;

                    
                        
                    default:
                        throw new NotSupportedException($"Type '{value.GetType().Name}' is not supported for OPC UA writing.");
                }            
            
        }

        // public void WriteExtractorCommandBool(string tagName, bool value) {
        //     PLCTags.PLCTags.WriteTag(GetTagAddress(tagName), (bool)value);
        // }
       

        public int TaskStatus(string TagName)
        {
            return PLCTags.PLCTags.ReadTagInt(GetTagAddress(TagName),TagName);
        }


        public int ReadFaultRegister(string registerName)
        {
            return PLCTags.PLCTags.ReadTagInt(
                GetTagAddress(registerName),registerName
            );
        }
    }
}