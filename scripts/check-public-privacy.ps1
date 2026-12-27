[CmdletBinding()]
param([string]$ArtifactsPath)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
[xml]$versions = Get-Content -LiteralPath (Join-Path $root 'Directory.Build.props')
$version = [string]$versions.Project.PropertyGroup.WechatDuokaiVersion
$script:issues = [Collections.Generic.List[string]]::new()
$script:checked = 0
# Retain only the exact demo images reviewed for previous releases.
$reviewedScreenshots = @{
    'docs/assets/v1.6.0-about-light-901x513.png' = 'A9299C2C1E982AFA86C1AEBFCEC6398013A1152159ACD6E34B4643278D0C564F'
    'docs/assets/v1.6.0-confirm-dark.png' = '76151A3343B6B85074DB57975E043FA2C6B9710D930CDAD29A4D5B1D9E654A4A'
    'docs/assets/v1.6.0-exit-confirm-light.png' = '6F1D992BD71776715B031660C96E68AA7C0480E9651A8473C934B6BAE023F439'
    'docs/assets/v1.6.0-installer-christmas-light.png' = 'B6262EEBA89E8C3E093573B85EFEB0B8DA55E880E20381545975AF6E709AA690'
    'docs/assets/v1.6.0-installer-complete-light.png' = '177F8B94ABCC7C6D97177790D091AB56CFF71A03C27BDFA6D972621B9709EDD5'
    'docs/assets/v1.6.0-installer-light.png' = '2AB7427006759005D393B6F3AAB3170865DB75860FAEA60EAECA3A76C5F46FC8'
    'docs/assets/v1.6.0-installer-newyear-light.png' = '211440D3C4A9AC169DF65BB513D470BDD981C777629FD5E416D5F6CDE8F8BDC1'
    'docs/assets/v1.6.0-launch-dark-901x513.png' = '0516E0C3200A343991AFEE525A2A4A183D94467E91EDE2B44449CA6DBE4B60F7'
    'docs/assets/v1.6.0-launch-halloween-901x513.png' = 'A5866B1BDC0D15B038C926023641948ACCCAC407CF1C6489B124F5E07C1C4548'
    'docs/assets/v1.6.0-launch-halloween-light-901x513.png' = '4C44FD5A0B8EE8BD30C436AC78DF970629C78B8116B77E1508BE2B7DB178E780'
    'docs/assets/v1.6.0-launch-light-901x513.png' = '45650D90D7377F815A38F079ED208E6167F1779E0761B8BCE514D7E571185B59'
    'docs/assets/v1.6.0-main-christmas-901x513.png' = 'CA21B5D086615BCE5C238311C42020BF614D132826705090DA536B28EC7B5807'
    'docs/assets/v1.6.0-main-christmas-light-901x513.png' = '07727CA18DCBD8563783CC521E40CAC6B2B9B50408DC5ACDA6959B45F2C47E74'
    'docs/assets/v1.6.0-main-dark-1920x1080.png' = '78B2BAEAF5B7CF174673148B1D8575CD340D1F11CB5D2F89E9279E1C8C3641FD'
    'docs/assets/v1.6.0-main-dark-901x513.png' = '842E288C7AED5E153FFE33AD8C1E34BAF48DA207447265A696DF922108323849'
    'docs/assets/v1.6.0-main-halloween-901x513.png' = '4AA78F1060F4943B4A99F57E71B37B183E0DEA4348B18D14E786023B532D1071'
    'docs/assets/v1.6.0-main-halloween-light-901x513.png' = 'E0DB21A2A40DB4F5E248FEC81D1ED07CCC2FE23FE885BB9A639149D294ED4CBA'
    'docs/assets/v1.6.0-main-light-901x513.png' = 'C10B9A2A2B90704BE7B07ACE047B26C327BF99B5F4E17FC6E05E572B9BE92D39'
    'docs/assets/v1.6.0-main-newyear-901x513.png' = '687EADDE34A3C5CC6A97BC95BD0F9505B5BACF929F346A0ABA142D816989FB65'
    'docs/assets/v1.6.0-main-newyear-light-901x513.png' = '0150C9A73A1070ACB33B875C8DCA95C94CC7F7183CC60E1B898EA806FF8A79F8'
    'docs/assets/v1.6.0-main-ultrawide-light-3440x1392.png' = '5C82A9F6711BA7C7D2D63DEE7AF8D159CDF381F80F8676AEF63DA00C9BC1A3B3'
    'docs/assets/v1.6.0-picker-folder-light.png' = '239D584A31B55332C8DF52A299A9D5A1967E9AAFA5A5491B90D1FC6D3957212F'
    'docs/assets/v1.6.0-settings-dark-901x513.png' = '52869F3725DC326496996D1A3A96F330629419DA9E5E15A52682226B1B3806F6'
    'docs/assets/v1.6.0-settings-light-901x513.png' = 'C6BCD7CF7CA16715AC75A18CA0F3835FF19841CE906C3DB3DF2517612456A663'
    'docs/assets/v1.6.0-themes-christmas-901x513.png' = '3BFD30A2589F944ABF1B15BCEDC5D0EC6614EB7C830D5B2DECF292FD932D606B'
    'docs/assets/v1.6.0-themes-christmas-light-901x513.png' = 'C74E87D2FE03DDF354EF31C704FEEE55997CB2B3434C543AF6F0A43D24AB1CCF'
    'docs/assets/v1.6.0-themes-dark-901x513.png' = '0537DAFE6B408722B59AC018AE2E3A6D923D1FDEAA0F958127CED569B4567F93'
    'docs/assets/v1.6.0-themes-halloween-901x513.png' = 'C4A7A38967C0D3B5F2BF2302FD8944773686247BC3D2FB3152E9B4436989E973'
    'docs/assets/v1.6.0-themes-halloween-light-901x513.png' = 'CF830B866B8E20C2D286A46177CFFAB697525A0B232A2B42443D557E24C4F44C'
    'docs/assets/v1.6.0-themes-newyear-901x513.png' = '7EF7747BF9F319BB893A1F3C6FB1FDC4D3BAC4CD30AE3C923DAC7DEAA67869FB'
    'docs/assets/v1.6.0-themes-newyear-light-901x513.png' = 'EF851588BE2022EA412D74C9B437AA2E47C90F5E81D0C7CB4AC3C2C97EB1E180'
    'docs/assets/v1.6.0-uninstaller-christmas-light.png' = 'A8B7E244E15DB444B78D6BDC5043190804EBA6C937A3954DC93F1C7A74D3FBE1'
    'docs/assets/v1.6.0-uninstaller-christmas.png' = '6E7E518083469C94B9BFAD54609147E5B435D150DD8989B54191031A67A53694'
    'docs/assets/v1.6.0-uninstaller-light.png' = '022C64D199483903A1910DEAAFC146E36EF3A89421AFAF23EDE9DA920DD7F32F'
    'docs/assets/v1.6.0-uninstaller-newyear.png' = 'A8571725C20AE97308B3F3B18949FE94E2580185D700F3D1D6F6E80CB642CB96'
    'docs/assets/v1.5.0-about-light-901x513.png' = '3988485128370D97DD2A5D04104CD09157ABB37AA6158FAAA74E4EC06138C9F2'
    'docs/assets/v1.5.0-confirm-dark.png' = 'D5503B00851A8DEF712506FFEF5847E9022E40D80268DA151CB03891929D9DEA'
    'docs/assets/v1.5.0-exit-confirm-light.png' = '2B5267D02BDFAF66E6D37FA9CF29BAD8CCBE1927F488E122408ACC3E60EF84BE'
    'docs/assets/v1.5.0-installer-christmas-light.png' = '06D856DC99D55882CC1E42A87D883F7AB0F817F2D6F1ACC9E4B44199BD33EAA4'
    'docs/assets/v1.5.0-installer-complete-light.png' = 'EB6F3D67FC5683DFC0577AA635ACEE69042307985259D64BA9B23B22B1441CEE'
    'docs/assets/v1.5.0-installer-light.png' = '77AE3C75AEAC9218BD320533C61F569F4DD1F11C68216D6D57E69B82AB357164'
    'docs/assets/v1.5.0-launch-dark-901x513.png' = 'D8635EE41F95CF8560B2AF29E736730A01C20F08AC6C76AB60C9DC534EEDC1C5'
    'docs/assets/v1.5.0-launch-halloween-901x513.png' = '74A5EF68685801DA6414DD85453F238B3363542565BF78D5E566C6221AE13C1A'
    'docs/assets/v1.5.0-launch-halloween-light-901x513.png' = '34E7B320B07312F751C2A5E337B2BDF4AA9B9A3D57CA123F9A8018DBDC3C7454'
    'docs/assets/v1.5.0-launch-light-901x513.png' = '29840163CB9FC24FD93A3B48B07D566F3D4EF91757FDFFFBDA68EE456B4719ED'
    'docs/assets/v1.5.0-main-christmas-901x513.png' = 'CA21B5D086615BCE5C238311C42020BF614D132826705090DA536B28EC7B5807'
    'docs/assets/v1.5.0-main-christmas-light-901x513.png' = '07727CA18DCBD8563783CC521E40CAC6B2B9B50408DC5ACDA6959B45F2C47E74'
    'docs/assets/v1.5.0-main-dark-1920x1080.png' = '78B2BAEAF5B7CF174673148B1D8575CD340D1F11CB5D2F89E9279E1C8C3641FD'
    'docs/assets/v1.5.0-main-dark-901x513.png' = '842E288C7AED5E153FFE33AD8C1E34BAF48DA207447265A696DF922108323849'
    'docs/assets/v1.5.0-main-halloween-901x513.png' = '4AA78F1060F4943B4A99F57E71B37B183E0DEA4348B18D14E786023B532D1071'
    'docs/assets/v1.5.0-main-halloween-light-901x513.png' = 'E0DB21A2A40DB4F5E248FEC81D1ED07CCC2FE23FE885BB9A639149D294ED4CBA'
    'docs/assets/v1.5.0-main-light-901x513.png' = 'C10B9A2A2B90704BE7B07ACE047B26C327BF99B5F4E17FC6E05E572B9BE92D39'
    'docs/assets/v1.5.0-main-ultrawide-light-3440x1392.png' = 'E339748FE604686FF25A192912BD2362EA18D8AF415EF2DF29995E8D68E1A8F4'
    'docs/assets/v1.5.0-picker-folder-light.png' = '239D584A31B55332C8DF52A299A9D5A1967E9AAFA5A5491B90D1FC6D3957212F'
    'docs/assets/v1.5.0-settings-dark-901x513.png' = '1374CFAD1FFB36FBDAED045AB2C20BD055B7FB21CCD344AECD20A0C857A4714F'
    'docs/assets/v1.5.0-settings-light-901x513.png' = '0138D134E09CDADF7035322681E82846B9C4950089B8DFC880FF266B058E20D1'
    'docs/assets/v1.5.0-themes-christmas-901x513.png' = '3816CD573930727052CB362BC7963D65475948230E32F4BDD969445A77650E20'
    'docs/assets/v1.5.0-themes-christmas-light-901x513.png' = '73428CD81D32A28E224E694C82294435BF6D6FFDCA43E368BA74C977B1D1ADA3'
    'docs/assets/v1.5.0-themes-dark-901x513.png' = 'B2D844B90E07FC403FB02952AC412EA8888272CB5F8EA77DC90AB9FFF0981541'
    'docs/assets/v1.5.0-themes-halloween-901x513.png' = '25636F29FDE35B9E3669F9CA28A9BEF24CC00D531C566220613E08A7F7245491'
    'docs/assets/v1.5.0-themes-halloween-light-901x513.png' = '0D278758BE2703255CFFAF1DCD12F3B00DF11223BC401E8509D601B5AF29FAA3'
    'docs/assets/v1.5.0-uninstaller-christmas-light.png' = 'A8B7E244E15DB444B78D6BDC5043190804EBA6C937A3954DC93F1C7A74D3FBE1'
    'docs/assets/v1.5.0-uninstaller-christmas.png' = '6E7E518083469C94B9BFAD54609147E5B435D150DD8989B54191031A67A53694'
    'docs/assets/v1.5.0-uninstaller-light.png' = '022C64D199483903A1910DEAAFC146E36EF3A89421AFAF23EDE9DA920DD7F32F'
    'docs/assets/v1.4.0-about-light-901x513.png' = '4240B8AADCCBF3C342FE423EF7FFBBE30206F0B7C3E76BCFCB0B4C63ADD41299'
    'docs/assets/v1.4.0-confirm-dark.png' = 'F7AFF7A21DF28DB50BA13570991DB137A79E2549EC9F00A84156B856309B8417'
    'docs/assets/v1.4.0-exit-confirm-light.png' = '6DA2981F4A44417EAE12EC1022CCB29637FF7E01C935AA6B40621B07AE06E103'
    'docs/assets/v1.4.0-installer-complete-light.png' = 'E81D07B5831C7EEC2E56D83DF035FA95DC2F1078F8825AA86044E8D9DFA49BF6'
    'docs/assets/v1.4.0-installer-light.png' = '38762407B29399F8CD04334F84C295C484C220B7E77839264620E15B716F60D6'
    'docs/assets/v1.4.0-launch-dark-901x513.png' = 'CBAAB8928529977B8D5247705E44FAABEB2B7B5D53B23DF460D0819737751361'
    'docs/assets/v1.4.0-launch-halloween-901x513.png' = '6211B3783B4E9EC649C0C07EDA131B7D583FD9486C7C580BCC7A107E4E5B052D'
    'docs/assets/v1.4.0-launch-halloween-light-901x513.png' = '3881DD48D1A1D66D3E8B3E4E50618B0DB69E4F5BAB18F7E24AFD1E9E40B48E28'
    'docs/assets/v1.4.0-launch-light-901x513.png' = '179C5F04DBA184A529992314A189B0F0142CA2BB27660D0AABD531321A2C9E13'
    'docs/assets/v1.4.0-main-dark-1920x1080.png' = '78B2BAEAF5B7CF174673148B1D8575CD340D1F11CB5D2F89E9279E1C8C3641FD'
    'docs/assets/v1.4.0-main-dark-901x513.png' = '842E288C7AED5E153FFE33AD8C1E34BAF48DA207447265A696DF922108323849'
    'docs/assets/v1.4.0-main-halloween-901x513.png' = '41BCD1E19F62FD6E5D9F65E9300FA64172392EF4743695A392A2F0911845FA2C'
    'docs/assets/v1.4.0-main-halloween-light-901x513.png' = '1AE4F39D3C2D135B716C46DF4E8787A3A4A035DB6C212A3C3FAD0D89FD62B74C'
    'docs/assets/v1.4.0-main-light-901x513.png' = 'C10B9A2A2B90704BE7B07ACE047B26C327BF99B5F4E17FC6E05E572B9BE92D39'
    'docs/assets/v1.4.0-main-ultrawide-light-3440x1392.png' = '93ECB0C0D789F22EE4B7FE7BDCCCA968376F9BB792FB1E7F93B5520B7B4F38D2'
    'docs/assets/v1.4.0-picker-folder-light.png' = '239D584A31B55332C8DF52A299A9D5A1967E9AAFA5A5491B90D1FC6D3957212F'
    'docs/assets/v1.4.0-settings-dark-901x513.png' = '8F4110FB292442E0C635094762452900248FA38CB6182EED27F6B81A96E16728'
    'docs/assets/v1.4.0-settings-light-901x513.png' = '49AB2ED51679D0FDF8E24C0E5BC2A6E555B3A485B73DC489D4D48EEDCC7A85CB'
    'docs/assets/v1.4.0-themes-dark-901x513.png' = '115B52466EE6D57C8F6687B1743F412129911BCF2B3B6A59083B843D126A40B3'
    'docs/assets/v1.4.0-themes-halloween-901x513.png' = '9162D6134FB872942B2E8CE9685D53BA8F73DB4E7875C80282E6CD9930591DCE'
    'docs/assets/v1.4.0-themes-halloween-light-901x513.png' = '76EBFDF4D80AC353457CE45E3AEAF92CA3A3D13622004C7F844C684BB380780C'
    'docs/assets/v1.4.0-uninstaller-light.png' = '022C64D199483903A1910DEAAFC146E36EF3A89421AFAF23EDE9DA920DD7F32F'
    'docs/assets/v1.3.1-about-light-901x513.png' = 'AFE751E5E72D8B55014DF9E90E04138B20A5F8E6F7A3810D192AF95C14027E72'
    'docs/assets/v1.3.1-confirm-dark.png' = '46B05085C64E730E80FB40D9EC890EA2F67CAC7C71E3D47D0B8501D7044ABAF3'
    'docs/assets/v1.3.1-exit-confirm-light.png' = '30AF2372D234444936623C2301A2BB66561AAE44543BFD26B00346F56CC2336A'
    'docs/assets/v1.3.1-installer-complete-light.png' = '431121B5D343DDD1166971FE995CCC522D3DB4DE21DEC1D7649D93EFDBF0CB96'
    'docs/assets/v1.3.1-installer-light.png' = '41E20A5DA968EBD7BD7461116463D1C6A135C501F694FE32D1979C1A5479B686'
    'docs/assets/v1.3.1-main-dark-1920x1080.png' = '78B2BAEAF5B7CF174673148B1D8575CD340D1F11CB5D2F89E9279E1C8C3641FD'
    'docs/assets/v1.3.1-main-dark-901x513.png' = '842E288C7AED5E153FFE33AD8C1E34BAF48DA207447265A696DF922108323849'
    'docs/assets/v1.3.1-main-halloween-901x513.png' = '41BCD1E19F62FD6E5D9F65E9300FA64172392EF4743695A392A2F0911845FA2C'
    'docs/assets/v1.3.1-main-halloween-light-901x513.png' = '1AE4F39D3C2D135B716C46DF4E8787A3A4A035DB6C212A3C3FAD0D89FD62B74C'
    'docs/assets/v1.3.1-main-light-901x513.png' = 'C10B9A2A2B90704BE7B07ACE047B26C327BF99B5F4E17FC6E05E572B9BE92D39'
    'docs/assets/v1.3.1-main-ultrawide-light-3440x1392.png' = '7DEF7ECF24F5FBE3600E94209392D32136B7E131B7BDD9CC37A14AA715E2A27D'
    'docs/assets/v1.3.1-picker-folder-light.png' = '239D584A31B55332C8DF52A299A9D5A1967E9AAFA5A5491B90D1FC6D3957212F'
    'docs/assets/v1.3.1-settings-dark-901x513.png' = 'F09E106E6A5DE8A2861D582BC78C1372DF9403AC112CF18550892FC8A3C0F5F7'
    'docs/assets/v1.3.1-settings-light-901x513.png' = '246622436BD7E2720C6FE465B301082A66B4C08E2931C4FDE1D7C598A570E470'
    'docs/assets/v1.3.1-themes-dark-901x513.png' = '29FEB1EBB2DC02D2F515943324AB643C91D588F4263A6F4B7ED11074658C31CA'
    'docs/assets/v1.3.1-themes-halloween-901x513.png' = '6181B3A18CACB112704243C2D2BF1C4AF75F483879840C30213565AE24F14100'
    'docs/assets/v1.3.1-themes-halloween-light-901x513.png' = '8450E2674CEE571E66BDEE540709DFA311BF665F47F8ADCFB0DA090B93235C54'
    'docs/assets/v1.3.1-uninstaller-light.png' = '022C64D199483903A1910DEAAFC146E36EF3A89421AFAF23EDE9DA920DD7F32F'
    'docs/assets/v1.3.0-about-light-901x513.png' = 'B6E297C37080C30653A12C9E8DE9DE35703875D1200E16E147A7E0801F2BDA86'
    'docs/assets/v1.3.0-confirm-dark.png' = '9B39BF4C98A9E46A49CB97B14A2E99B42EE0F24C8BC8594F961A39DDE3A776B2'
    'docs/assets/v1.3.0-exit-confirm-light.png' = '6F1D992BD71776715B031660C96E68AA7C0480E9651A8473C934B6BAE023F439'
    'docs/assets/v1.3.0-installer-complete-light.png' = '839180C3102B293D062A2E818D39D705FC09EEBCF34FE828BA4BBE8AD81147C2'
    'docs/assets/v1.3.0-installer-light.png' = 'EF780311A7615C706A775AB83C502F6EAB387C20F75099BD732F3F702CB7260F'
    'docs/assets/v1.3.0-main-dark-1920x1080.png' = 'B7BE29DD7ED59B28699130294D94578DEAA098DEA2D17EBCEF1D1AC4A3A960BC'
    'docs/assets/v1.3.0-main-dark-901x513.png' = 'C0EDB526421E77EDEA22DE28F08ECF6761263E8F899720D74060D4E1A6CC3EB9'
    'docs/assets/v1.3.0-main-halloween-901x513.png' = '41BCD1E19F62FD6E5D9F65E9300FA64172392EF4743695A392A2F0911845FA2C'
    'docs/assets/v1.3.0-main-halloween-light-901x513.png' = '88D78E2438D708C4CBF4F359F03020F90639FB7553C23EA3E2EA9C6AE1186AF9'
    'docs/assets/v1.3.0-main-light-901x513.png' = '364F59F67D00F3461BB2F8BE5535444B5773AAF8CE989B8CB4B5550F990D286C'
    'docs/assets/v1.3.0-main-ultrawide-light-3440x1392.png' = 'AF4C9ACBDDD236EEFA873EA0CB5CDB3E205BAED40A27A3ED343FDD96CA1AB52E'
    'docs/assets/v1.3.0-picker-folder-light.png' = '239D584A31B55332C8DF52A299A9D5A1967E9AAFA5A5491B90D1FC6D3957212F'
    'docs/assets/v1.3.0-settings-dark-901x513.png' = 'BD0EDCD67530210CE69B9D7A48F4A41B1DB51D89C5B9871D140FB09DCE2D2119'
    'docs/assets/v1.3.0-settings-light-901x513.png' = 'C43EEFEA77A23AC56C308C1D8E60A27F96BAFCA72FE4E607EBAE5E3924A65D73'
    'docs/assets/v1.3.0-themes-dark-901x513.png' = 'A1B7B1751CF5906A7B540AD13C56D12C08A8C1CF232E2D07113C752BEB31ADC6'
    'docs/assets/v1.3.0-themes-halloween-901x513.png' = 'C2B248DD77D061C5FA891E59C9B3BE9864BB2BE899B989550D57B28071F2B8CE'
    'docs/assets/v1.3.0-themes-halloween-light-901x513.png' = '4B5E930E78C78FAAB1667076A2005EA5B707FE9F6F324BF65C90E730FEE41937'
    'docs/assets/v1.3.0-uninstaller-light.png' = '972E4449C90D4C69FB594F252D1DD43AB5D2DC4876ED9062BD244468CEBDFEDE'
    'docs/assets/v1.2.3-main-dark-901x513.png' = '6F2F2AEFDB0A6299036893CC21EEB6C211EB21DC735CE79EA8726480A17C2D0F'
    'docs/assets/v1.2.3-main-light-901x513.png' = 'FE608637857F3EEBE86039483F5A804F8FDB34F10A055AC860DAE91A4441A42C'
    'docs/assets/v1.2.3-settings-dark-901x513.png' = 'B19812609E267F6EA53F08AE5580D583F12916D01E396E77E7062ACB209F5E85'
    'docs/assets/v1.2.3-settings-light-901x513.png' = '9BB4C653074ABEC78B3DA5BB3BAE4306833AEBB18A7A731294CF556BE8150D9F'
}
$privatePath = '(?i)\b[a-z]:\\(?:Users\\(?!Public\\|Default\\|runneradmin\\)|Acode\\|A IDM download path\\|中文安装地址\\|EnglishDownloadInstallPath\\|Visual Studio\\)'
$credential = '(?:gh[pousr]_[a-zA-Z0-9]{30,}|github_pat_[a-zA-Z0-9_]{50,}|AKIA[A-Z0-9]{16}|-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----)'

function Test-PublicBytes([string]$name, [byte[]]$bytes) {
    $script:checked++
    if ($name -match '(?i)(^|/|\\)(\.env(?:\..*)?|settings\.ini(?:\.bak)?|theme\.ini|diagnostic-[^/\\]+\.txt)$|\.(?:pfx|p12|pem|suo|pdb|dmp)$') {
        $script:issues.Add("禁止发布的本地数据或密钥文件：$name")
    }
    if ($name -match '(?i)\.(png|ico|jpg|jpeg)$') { return }
    $texts = @([Text.Encoding]::UTF8.GetString($bytes))
    if ($name -match '(?i)\.(exe|dll)$') { $texts += [Text.Encoding]::Unicode.GetString($bytes) }
    foreach ($text in $texts) {
        $normalized = $text.Replace('\\', '\')
        if ([regex]::IsMatch($normalized, $privatePath)) { $script:issues.Add("未脱敏的本机路径：$name") }
        if ([regex]::IsMatch($text, $credential)) { $script:issues.Add("疑似访问凭据：$name") }
    }
}

$tracked = & git -c core.quotepath=false -C $root ls-files --cached --others --exclude-standard
if ($LASTEXITCODE -ne 0) { throw '无法枚举待发布源码。' }
foreach ($relative in $tracked) {
    $path = Join-Path $root $relative
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { continue }
    if ($relative -match '^docs/assets/v[0-9].*\.png$' -and
        $relative -notmatch '-logo-' -and -not $relative.StartsWith('docs/assets/v1.1.8-') -and
        -not $relative.StartsWith('docs/assets/v1.1.9-') -and
        -not $relative.StartsWith('docs/assets/v1.1.10-') -and
        -not $relative.StartsWith('docs/assets/v1.1.11-') -and
        -not $relative.StartsWith('docs/assets/v1.2.0-') -and
        -not $relative.StartsWith('docs/assets/v1.2.1-') -and
        -not $relative.StartsWith('docs/assets/v1.2.2-') -and
        -not ($reviewedScreenshots.ContainsKey($relative) -and (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -eq $reviewedScreenshots[$relative]) -and
        -not $relative.StartsWith('docs/assets/v' + $version + '-')) {
        $script:issues.Add("旧的非演示界面图片不再进入当前发布树：$relative")
    }
    Test-PublicBytes $relative ([IO.File]::ReadAllBytes($path))
}

if ($ArtifactsPath) {
    Add-Type -AssemblyName System.IO.Compression
    $drop = (Resolve-Path -LiteralPath $ArtifactsPath).Path
    foreach ($file in Get-ChildItem -LiteralPath $drop -File -Recurse -Force) {
        $relative = $file.FullName.Substring($drop.Length).TrimStart('\', '/')
        if ($file.Extension -ne '.zip') {
            Test-PublicBytes ('artifact/' + $relative) ([IO.File]::ReadAllBytes($file.FullName))
            continue
        }
        $stream = [IO.File]::OpenRead($file.FullName)
        try {
            $zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Read)
            try {
                $total = 0L
                foreach ($entry in $zip.Entries) {
                    $total += $entry.Length
                    if ($entry.Length -gt 20MB -or $total -gt 150MB) { throw '发布 ZIP 超出扫描大小限制。' }
                    if ($entry.FullName.EndsWith('/')) { continue }
                    $input = $entry.Open()
                    $memory = [IO.MemoryStream]::new()
                    try { $input.CopyTo($memory); Test-PublicBytes ($relative + '::' + $entry.FullName) $memory.ToArray() }
                    finally { $input.Dispose(); $memory.Dispose() }
                }
            } finally { $zip.Dispose() }
        } finally { $stream.Dispose() }
    }
}
if ($script:issues.Count) {
    $script:issues | Sort-Object -Unique | ForEach-Object { Write-Host $_ }
    throw '公开资料隐私检查未通过；报告不输出实际凭据值。'
}
"公开资料隐私检查通过：$script:checked 个文件或 ZIP 条目。"
