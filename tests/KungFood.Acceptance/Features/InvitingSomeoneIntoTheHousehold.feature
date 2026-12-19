Feature: Inviting someone into the household
  An owner makes a link, and a new person opens it, creates an account and joins the household.

  Scenario: An owner makes an invitation link and a new person joins with it
    Given "Casey Cook" has created an account and is signed in
    When I open my account
    And I make an invitation link
    Then my invitation link is in the list from "Casey Cook"
    When "Alex Rivera" opens the invitation link on the second device
    And "Alex Rivera" creates an account with a password on the second device
    And "Alex Rivera" joins the household on the second device
    And "Alex Rivera" opens their account on the second device
    Then "Alex Rivera" on the second device is in the household "Casey Cook's household"
