Feature: Inviting someone into the household
  An owner makes a link, and a new person opens it and creates an account, which joins the household.

  Scenario: An owner makes an invitation link and a new person joins with it
    Given "Casey Cook" has created an account and is signed in
    When I open my account
    And I make an invitation link
    Then my invitation link is in the list from "Casey Cook"
    When "Alex Rivera" opens the invitation link on the second device
    And "Alex Rivera" creates an account with a password on the second device
    Then "Alex Rivera" is taken to the recipes on the second device
    When "Alex Rivera" opens their account on the second device
    Then "Alex Rivera" on the second device is in the household "Casey Cook's household"
